using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Service.Isapi;

/// <summary>
/// Builds the HttpClientHandler used for every ISAPI call to a Hikvision clock.
///
/// Hikvision clocks serve HTTPS with a factory self-signed certificate (often
/// expired), reached through the residential's dynamic public IP, so neither a
/// public CA nor hostname validation can work. Certificates that pass normal
/// validation are accepted as usual. Otherwise the certificate is accepted only
/// when its SHA-256 fingerprint is listed in ISAPI_TRUSTED_CERT_SHA256
/// (certificate pinning). Without that variable the behaviour is unchanged:
/// strict validation.
/// </summary>
public static class IsapiHttpHandlerFactory
{
    public const string TrustedFingerprintsVariable = "ISAPI_TRUSTED_CERT_SHA256";

    public static HttpClientHandler Create()
    {
        var handler = new HttpClientHandler();

        var user = Environment.GetEnvironmentVariable("ISAPI_USER");
        var pass = Environment.GetEnvironmentVariable("ISAPI_PASSWORD");
        if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(pass))
        {
            handler.Credentials = new NetworkCredential(user, pass);
        }

        var pinned = ParseFingerprints(Environment.GetEnvironmentVariable(TrustedFingerprintsVariable));
        if (pinned.Count > 0)
        {
            handler.ServerCertificateCustomValidationCallback =
                (_, certificate, _, errors) => IsTrusted(certificate, errors, pinned);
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
        X509Certificate2? certificate,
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

        var fingerprint = Convert.ToHexString(SHA256.HashData(certificate.RawData));
        return pinnedFingerprints.Contains(fingerprint);
    }
}
