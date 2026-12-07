using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LMS.Helpers
{
    /// <summary>
    /// HMAC-SHA256 verification for signed webhooks. The signed payload is
    /// timestamp + "." + raw request body; comparison is constant-time.
    /// </summary>
    public static class WebhookSignatureVerifier
    {
        public static bool TryVerify(
            string secret,
            string? timestampHeader,
            string? signatureHeader,
            string rawBody,
            out string normalizedSignature,
            int maxSkewSeconds = 300,
            DateTimeOffset? now = null)
        {
            normalizedSignature = string.Empty;

            if (string.IsNullOrWhiteSpace(secret) ||
                !long.TryParse(timestampHeader, NumberStyles.Integer, CultureInfo.InvariantCulture, out var timestamp) ||
                string.IsNullOrWhiteSpace(signatureHeader))
                return false;

            var current = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
            if (Math.Abs(current - timestamp) > maxSkewSeconds)
                return false;

            var provided = signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)
                ? signatureHeader["sha256=".Length..]
                : signatureHeader;
            if (provided.Length != 64)
                return false;

            byte[] providedBytes;
            try
            {
                providedBytes = Convert.FromHexString(provided);
            }
            catch (FormatException)
            {
                return false;
            }

            var payload = Encoding.UTF8.GetBytes($"{timestamp}.{rawBody}");
            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload);
            if (!CryptographicOperations.FixedTimeEquals(expected, providedBytes))
                return false;

            normalizedSignature = provided.ToLowerInvariant();
            return true;
        }
    }
}
