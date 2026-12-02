using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Service.Isapi;
using Xunit;

namespace Service.Tests;

public class IsapiCertificatePinningTests
{
    private static X509Certificate2 SelfSigned(string cn, DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={cn}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(notBefore, notAfter);
    }

    private static string Fingerprint(X509Certificate2 cert) =>
        Convert.ToHexString(SHA256.HashData(cert.RawData));

    [Fact]
    public void ParseFingerprints_AcceptsColonSeparatedLowercaseAndLists()
    {
        var a = new string('a', 64);
        var colon = string.Join(':', Enumerable.Range(0, 32).Select(_ => "BB"));

        var parsed = IsapiHttpHandlerFactory.ParseFingerprints($" {a} ;{colon},  not-a-fingerprint ");

        Assert.Equal(2, parsed.Count);
        Assert.Contains(new string('A', 64), parsed);
        Assert.Contains(new string('B', 64), parsed);
    }

    [Fact]
    public void ParseFingerprints_EmptyOrMissingMeansNoPins()
    {
        Assert.Empty(IsapiHttpHandlerFactory.ParseFingerprints(null));
        Assert.Empty(IsapiHttpHandlerFactory.ParseFingerprints("   "));
        Assert.Empty(IsapiHttpHandlerFactory.ParseFingerprints("1234"));
    }

    [Fact]
    public void IsTrusted_AcceptsPinnedExpiredSelfSignedCertificate()
    {
        using var cert = SelfSigned("tmp_comm.cert", DateTimeOffset.UtcNow.AddYears(-3), DateTimeOffset.UtcNow.AddYears(-1));
        var pins = IsapiHttpHandlerFactory.ParseFingerprints(Fingerprint(cert));

        var errors = SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch;

        Assert.True(IsapiHttpHandlerFactory.IsTrusted(cert, errors, pins));
    }

    [Fact]
    public void IsTrusted_RejectsUnpinnedCertificateWithErrors()
    {
        using var pinned = SelfSigned("pinned", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        using var other = SelfSigned("other", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        var pins = IsapiHttpHandlerFactory.ParseFingerprints(Fingerprint(pinned));

        Assert.False(IsapiHttpHandlerFactory.IsTrusted(other, SslPolicyErrors.RemoteCertificateChainErrors, pins));
    }

    [Fact]
    public void IsTrusted_WithoutPinsKeepsStrictValidation()
    {
        using var cert = SelfSigned("clock", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        var none = IsapiHttpHandlerFactory.ParseFingerprints(null);

        Assert.False(IsapiHttpHandlerFactory.IsTrusted(cert, SslPolicyErrors.RemoteCertificateChainErrors, none));
        Assert.True(IsapiHttpHandlerFactory.IsTrusted(cert, SslPolicyErrors.None, none));
    }

    [Fact]
    public void IsTrusted_RejectsMissingCertificate()
    {
        var pins = IsapiHttpHandlerFactory.ParseFingerprints(new string('A', 64));

        Assert.False(IsapiHttpHandlerFactory.IsTrusted(null, SslPolicyErrors.RemoteCertificateNotAvailable, pins));
    }

    [Fact]
    public void Create_InstallsValidationCallbackOnlyWhenPinsAreConfigured()
    {
        var previous = Environment.GetEnvironmentVariable(IsapiHttpHandlerFactory.TrustedFingerprintsVariable);
        try
        {
            Environment.SetEnvironmentVariable(IsapiHttpHandlerFactory.TrustedFingerprintsVariable, null);
            using (var strict = IsapiHttpHandlerFactory.Create())
            {
                Assert.Null(strict.SslOptions.RemoteCertificateValidationCallback);
                Assert.Null(strict.SslOptions.CipherSuitesPolicy);
            }

            Environment.SetEnvironmentVariable(IsapiHttpHandlerFactory.TrustedFingerprintsVariable, new string('A', 64));
            using (var pinned = IsapiHttpHandlerFactory.Create())
            {
                Assert.NotNull(pinned.SslOptions.RemoteCertificateValidationCallback);
                if (!OperatingSystem.IsWindows())
                {
                    var suites = pinned.SslOptions.CipherSuitesPolicy!.AllowedCipherSuites!.ToList();
                    Assert.Contains(TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA, suites);
                    Assert.Contains(TlsCipherSuite.TLS_RSA_WITH_AES_128_CBC_SHA, suites);
                    Assert.True(
                        suites.IndexOf(TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256)
                        < suites.IndexOf(TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA));
                }
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(IsapiHttpHandlerFactory.TrustedFingerprintsVariable, previous);
        }
    }
}
