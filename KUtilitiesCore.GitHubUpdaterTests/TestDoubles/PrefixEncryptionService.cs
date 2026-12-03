using KUtilitiesCore.Encryption;

namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Servicio de cifrado de prueba: antepone <c>ENC:</c> al cifrar y falla con un texto sin ese prefijo.
    /// </summary>
    public sealed class PrefixEncryptionService : IEncryptionService
    {
        public const string Prefix = "ENC:";

        public string Encrypt(string plainText) => Prefix + plainText;

        public string Decrypt(string cipherText)
        {
            if (cipherText == null || !cipherText.StartsWith(Prefix, StringComparison.Ordinal))
                throw new System.Security.Cryptography.CryptographicException("Texto no cifrado por el doble de prueba.");
            return cipherText.Substring(Prefix.Length);
        }
    }
}
