using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace LMS.Helpers
{
    /// <summary>
    /// Protects secrets before they are stored in the database.
    /// Keys are persisted outside the database by Program.cs, so this does not
    /// require any schema changes.
    /// </summary>
    public interface ISecretProtector
    {
        string? Protect(string? value);
        string? Unprotect(string? value);
    }

    public sealed class SecretProtector : ISecretProtector
    {
        private const string Purpose = "LMS.Secrets.v1";

        private readonly IDataProtector _protector;

        public SecretProtector(IDataProtectionProvider provider)
        {
            _protector = provider.CreateProtector(Purpose);
        }

        public string? Protect(string? value) =>
            string.IsNullOrEmpty(value) ? value : _protector.Protect(value);

        public string? Unprotect(string? value)
        {
            if (string.IsNullOrEmpty(value)) return value;

            try
            {
                return _protector.Unprotect(value);
            }
            catch (CryptographicException)
            {
                // Values saved before encryption was introduced are plain text.
                // They are returned as-is so a subsequent save can re-protect them.
                return value;
            }
        }
    }
}
