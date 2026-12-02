using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Service.Isapi;

/// <summary>
/// Builds the HTTP handler used for every ISAPI call to a Hikvision clock.
///
/// Hikvision clocks serve HTTPS with a factory self-signed certificate (often
/// expired), reached through the residential's dynamic public IP, so neither a
/// public CA nor hostname validation can work. Certificates that pass normal
/// validation are accepted as usual. Otherwise the certificate is accepted only
/// when its SHA-256 fingerprint is listed in ISAPI_TRUSTED_CERT_SHA256
/// (certificate pinning). Without that variable the behaviour is unchanged:
/// strict validation and the platform's default cipher suites.
///
/// Older Hikvision firmware only negotiates TLS 1.2 with RSA key exchange and
/// AES-CBC-SHA, which .NET on Linux leaves out of its defaults. When pins are
/// configured, those two suites are appended after the modern ones for ISAPI
/// calls only: the pinned fingerprint still authenticates the clock.
/// </summary>
public static class IsapiHttpHandlerFactory
{
    public const string TrustedFingerprintsVariable = "ISAPI_TRUSTED_CERT_SHA256";

    /// <summary>Modern suites first, then the two legacy ones old Hikvision firmware needs.</summary>
    public static readonly IReadOnlyList<TlsCipherSuite> PinnedClockCipherSuites =
    [
        TlsCipherSuite.TLS_AES_256_GCM_SHA384,
        TlsCipherSuite.TLS_AES_128_GCM_SHA256,
        TlsCipherSuite.TLS_CHACHA20_POLY1305_SHA256,
        TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384,
        TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256,
        TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384,
        TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256,
        TlsCipherSuite.TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256,
        TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA,
        TlsCipherSuite.TLS_RSA_WITH_AES_128_CBC_SHA,
    ];

    public static SocketsHttpHandler Create()
    {
        var handler = new SocketsHttpHandler();

        var user = Environment.GetEnvironmentVariable("ISAPI_USER");
        var pass = Environment.GetEnvironmentVariable("ISAPI_PASSWORD");
        if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(pass))
        {
            handler.Credentials = new NetworkCredential(user, pass);
        }

        var pinned = ParseFingerprints(Environment.GetEnvironmentVariable(TrustedFingerprintsVariable));
        if (pinned.Count > 0)
        {
            handler.SslOptions.RemoteCertificateValidationCallback =
                (_, certificate, _, errors) => IsTrusted(certificate, errors, pinned);

            // CipherSuitesPolicy is not supported on Windows (Schannel decides there).
            if (!OperatingSystem.IsWindows())
            {
                handler.SslOptions.CipherSuitesPolicy = new CipherSuitesPolicy(PinnedClockCipherSuites);
            }
        }

        return handler;
    }

    /// <summary>
    /// Accepts "AA:BB:..", "aabb..", separated by commas, semicolons or whitespace.
    /// Entries that are not 64 hex characters are ignored.
    /// </summary>
    public static IReadOnlySet<string> ParseFingerprints(string? raw)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return result;
        }

        foreach (var entry in raw.Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            var normalized = entry.Replace(":", string.Empty).Trim().ToUpperInvariant();
            if (normalized.Length == 64 && normalized.All(Uri.IsHexDigit))
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    public static bool IsTrusted(
        X509Certificate? certificate,
        SslPolicyErrors errors,
        IReadOnlySet<string> pinnedFingerprints)
    {
        if (errors == SslPolicyErrors.None)
        {
            return true;
        }

        if (certificate is null || pinnedFingerprints.Count == 0)
        {
            return false;
        }

        var fingerprint = Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));
        return pinnedFingerprints.Contains(fingerprint);
    }
}
