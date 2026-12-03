using System;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace KUtilitiesCore.Encryption.Tests
{
    /// <summary>
    /// Pruebas del servicio DPAPI. La anotación de plataforma solo informa al analizador (CA1416);
    /// la ejecución real se controla con <see cref="OSConditionAttribute"/>.
    /// </summary>
    [TestClass]
    [SupportedOSPlatform("windows")]
    public class DpapiEncryptionServiceTests
    {
        private const string Plain = "token-de-prueba";

        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        [DataRow(DataProtectionScope.CurrentUser)]
        [DataRow(DataProtectionScope.LocalMachine)]
        public void EncryptDecrypt_RoundTrip_ReturnsOriginal(DataProtectionScope scope)
        {
            IEncryptionService service = FactoryEncryptionService.GetDPAPIEncryptionService(scope);

            string cipher = service.Encrypt(Plain);

            Assert.AreNotEqual(Plain, cipher);
            Assert.AreEqual(Plain, service.Decrypt(cipher));
        }

        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void Encrypt_ReturnsValidBase64_DifferentFromOriginal()
        {
            IEncryptionService service = FactoryEncryptionService.GetDPAPIEncryptionService();

            string cipher = service.Encrypt(Plain);

            byte[] bytes = Convert.FromBase64String(cipher);
            Assert.IsTrue(bytes.Length > 0);
            Assert.AreNotEqual(Plain, cipher);
        }

        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void EncryptDecrypt_EmptyString_ReturnsEmptyString()
        {
            IEncryptionService service = FactoryEncryptionService.GetDPAPIEncryptionService();

            string cipher = service.Encrypt(string.Empty);

            Assert.AreEqual(string.Empty, service.Decrypt(cipher));
        }

        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void Decrypt_NotBase64_ThrowsFormatException()
        {
            IEncryptionService service = FactoryEncryptionService.GetDPAPIEncryptionService();

            Assert.Throws<FormatException>(() => service.Decrypt("esto no es base64 !!!"));
        }

        [TestMethod]
        [OSCondition(OperatingSystems.Windows)]
        public void Decrypt_ValidBase64NotFromDpapi_ThrowsCryptographicException()
        {
            IEncryptionService service = FactoryEncryptionService.GetDPAPIEncryptionService();
            string notDpapi = Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });

            Assert.Throws<CryptographicException>(() => service.Decrypt(notDpapi));
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public void GetDPAPIEncryptionService_OnNonWindows_ThrowsPlatformNotSupported()
        {
            var ex = Assert.Throws<PlatformNotSupportedException>(
                () => FactoryEncryptionService.GetDPAPIEncryptionService());

            Assert.AreEqual("DPAPI solo está disponible en Windows.", ex.Message);
        }
    }
}
