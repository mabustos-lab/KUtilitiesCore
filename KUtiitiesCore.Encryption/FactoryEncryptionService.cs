using System;
using System.Linq;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace KUtilitiesCore.Encryption
{
    /// <summary>
    /// Punto de entrada único para obtener instancias de los servicios de hash y encriptación,
    /// de modo que el consumidor no dependa de las implementaciones concretas.
    /// </summary>
    public static class FactoryEncryptionService
    {
        /// <summary>
        /// Crea el servicio para generar un Hash de contraseña con sal aleatoria
        /// </summary>
        /// <param name = "useSaltHashOrder" > Indica si se debe usar el orden Sal-Hash o Hash-Salt</param>
        /// <param name="maximumSaltLength">Tamaño en Bytes de la Sal</param>
        /// <param name="iterations">Número de iteraciones para derivar la clave</param>
        /// <returns>Una instancia de <see cref="IHashService"/> lista para usar.</returns>
        public static IHashService GetHashServise(bool useSaltHashOrder = true, int maximumSaltLength = 32, int iterations = 10000)
        {
            return new HashService(useSaltHashOrder, maximumSaltLength, iterations);
        }
        /// <summary>
        /// Implementación básica de IEncryptionService.
        /// </summary>
        /// <returns>Una instancia de <see cref="IEncryptionService"/> basada en Base64.</returns>
        public static IEncryptionService GetBase64EncryptionService()
        {
            return new Base64EncryptionService();
        }
        /// <summary>
        /// Implementación Data Protection API
        /// </summary>
        /// <remarks>
        /// Es la alternativa recomendada frente a servicios con claves fijas (como
        /// <see cref="GetAesEncryptionService"/>) cuando el binario se distribuye: DPAPI delega al
        /// sistema operativo la protección de la clave, de modo que el ciphertext no puede
        /// descifrarse con el propio ensamblado. Solo está disponible en Windows: el método
        /// está anotado con <c>[SupportedOSPlatform("windows")]</c>, por lo que un consumidor que lo
        /// llame sin guarda de plataforma recibe la advertencia CA1416.
        /// </remarks>
        /// <param name="scope">Alcance de la protección: usuario actual (por omisión) o equipo.</param>
        /// <returns>Una instancia de <see cref="IEncryptionService"/> basada en DPAPI.</returns>
        /// <exception cref="PlatformNotSupportedException">El sistema operativo no es Windows.</exception>
        /// <example>
        /// <code>
        /// if (OperatingSystem.IsWindows())
        /// {
        ///     IEncryptionService dpapi = FactoryEncryptionService.GetDPAPIEncryptionService();
        ///     string cifrado = dpapi.Encrypt("secreto");
        /// }
        /// </code>
        /// </example>
        [SupportedOSPlatform("windows")]
        public static IEncryptionService GetDPAPIEncryptionService(DataProtectionScope scope = DataProtectionScope.CurrentUser)
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("DPAPI solo está disponible en Windows.");
            }

            return new DPAPIEncryptServise() { Scope = scope };
        }
        /// <summary>
        /// Servicio de encriptación usando AES.
        /// </summary>
        /// <param name="key">La clave debe tener 16, 24 o 32 bytes para AES (128, 192 o 256 bits)</param>
        /// <returns>Una instancia de <see cref="IEncryptionService"/> basada en AES.</returns>
        public static IEncryptionService GetAesEncryptionService(string key)
        {
            return new AesEncryptionService(key);
        }
    }
}
