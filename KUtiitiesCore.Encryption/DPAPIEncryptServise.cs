using System;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace KUtilitiesCore.Encryption
{
    /// <summary>
    /// Servicio de cifrado basado en la Data Protection API (DPAPI) de Windows.
    /// </summary>
    /// <remarks>
    /// La clave la administra el sistema operativo, ligada al usuario (<see cref="DataProtectionScope.CurrentUser"/>)
    /// o al equipo (<see cref="DataProtectionScope.LocalMachine"/>). El texto cifrado se entrega en Base64.
    /// </remarks>
    [SupportedOSPlatform("windows")]
    sealed class DPAPIEncryptServise : IEncryptionService
    {
        /// <summary>
        /// Alcance de la protección. Por omisión, el usuario actual.
        /// </summary>
        public DataProtectionScope Scope { get; set; } = DataProtectionScope.CurrentUser;

        /// <summary>
        /// Descifra un texto Base64 producido por <see cref="Encrypt"/>.
        /// </summary>
        /// <param name="cipherText">Texto cifrado en Base64.</param>
        /// <returns>El texto original.</returns>
        /// <exception cref="FormatException">El texto no es Base64 válido.</exception>
        /// <exception cref="CryptographicException">Los datos no fueron protegidos con DPAPI o con este alcance.</exception>
        public string Decrypt(string cipherText)
        {
            byte[] bData = Convert.FromBase64String(cipherText);
            byte[] decryptedData = ProtectedData.Unprotect(bData, null, Scope);
            return Encoding.UTF8.GetString(decryptedData);
        }

        /// <summary>
        /// Cifra un texto con DPAPI y devuelve el resultado en Base64.
        /// </summary>
        /// <param name="plainText">Texto a proteger.</param>
        /// <returns>El texto cifrado en Base64.</returns>
        public string Encrypt(string plainText)
        {
            byte[] bData = Encoding.UTF8.GetBytes(plainText);

            byte[] encryptedData = ProtectedData.Protect(bData, null, Scope);
            return Convert.ToBase64String(encryptedData);
        }
    }
}
