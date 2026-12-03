using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using KUtilitiesCore.Encryption;
using KUtilitiesCore.GitHubUpdater.Interface;

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Proveedor de token que lo guarda cifrado en un archivo propio, separado de la configuración de la aplicación.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Persistir el token es una elección explícita del consumidor. El archivo se puede borrar o rotar sin tocar
    /// el JSON de configuración. No hay caché: cada <see cref="GetTokenAsync"/> lee y descifra de nuevo, de modo que
    /// el texto plano vive lo menos posible y un <see cref="SetToken"/> hecho por otro proceso se ve de inmediato.
    /// </para>
    /// <para>
    /// Dentro de un proceso, las lecturas y escrituras del mismo archivo se turnan. Entre procesos no hay bloqueo:
    /// si otro proceso mantiene el archivo abierto más tiempo que los reintentos, <see cref="SetToken"/> lanza
    /// <see cref="IOException"/> o <see cref="UnauthorizedAccessException"/> y el token anterior se conserva.
    /// </para>
    /// <para>
    /// La ruta es obligatoria (no hay valor por omisión en la carpeta temporal). Se recomienda una carpeta del
    /// usuario, por ejemplo <c>%LOCALAPPDATA%\&lt;aplicación&gt;\github-token.bin</c>.
    /// </para>
    /// <para>
    /// Límites de DPAPI: con <see cref="DataProtectionScope.CurrentUser"/> no se protege el token frente al mismo
    /// usuario de Windows ni frente a malware que corra con su sesión; con <see cref="DataProtectionScope.LocalMachine"/>
    /// no se aísla entre los usuarios locales del equipo. Si otra cuenta (por ejemplo, un instalador elevado) intenta
    /// leer el archivo, el descifrado falla y la aplicación debe volver a aprovisionar el token.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// string ruta = Path.Combine(
    ///     Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiApp", "github-token.bin");
    /// if (OperatingSystem.IsWindows())
    /// {
    ///     var proveedor = EncryptedFileTokenProvider.CreateWithDpapi(ruta);
    ///     proveedor.SetToken(tokenRecibido);   // una sola vez, al aprovisionar
    ///     var servicio = new GitHubUpdateService(info, proveedor);
    /// }
    /// </code>
    /// </example>
    public sealed class EncryptedFileTokenProvider : IGitHubTokenProvider
    {
        private const int ReplaceAttempts = 10;

        // Un bloqueo por archivo, compartido entre instancias: Windows no permite reemplazar un archivo
        // mientras un lector lo tiene abierto, y las lecturas continuas dejarían sin turno a SetToken.
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> FileGates =
            new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        private readonly IEncryptionService _encryptionService;
        private readonly SemaphoreSlim _fileGate;

        /// <summary>
        /// Inicializa el proveedor con un servicio de cifrado y la ruta del archivo.
        /// </summary>
        /// <param name="encryptionService">Servicio que cifra y descifra el token.</param>
        /// <param name="filePath">Ruta del archivo que contendrá el texto cifrado.</param>
        /// <exception cref="ArgumentNullException"><paramref name="encryptionService"/> o <paramref name="filePath"/> es <c>null</c>.</exception>
        /// <exception cref="ArgumentException"><paramref name="filePath"/> es una cadena vacía.</exception>
        public EncryptedFileTokenProvider(IEncryptionService encryptionService, string filePath)
        {
            _encryptionService = encryptionService ?? throw new ArgumentNullException(nameof(encryptionService));
            ArgumentException.ThrowIfNullOrEmpty(filePath);
            FilePath = filePath;
            _fileGate = FileGates.GetOrAdd(Path.GetFullPath(filePath), _ => new SemaphoreSlim(1, 1));
        }

        /// <summary>
        /// Ruta del archivo que contiene el token cifrado.
        /// </summary>
        public string FilePath { get; }

        /// <summary>
        /// Crea un proveedor que cifra el archivo con DPAPI de Windows.
        /// </summary>
        /// <param name="filePath">Ruta del archivo del token.</param>
        /// <param name="scope">Alcance de DPAPI: usuario actual (por omisión) o equipo.</param>
        /// <returns>El proveedor listo para usar.</returns>
        /// <exception cref="PlatformNotSupportedException">El sistema operativo no es Windows.</exception>
        [SupportedOSPlatform("windows")]
        public static EncryptedFileTokenProvider CreateWithDpapi(
            string filePath,
            DataProtectionScope scope = DataProtectionScope.CurrentUser)
            => new(FactoryEncryptionService.GetDPAPIEncryptionService(scope), filePath);

        /// <summary>
        /// Cifra el token y reemplaza el archivo de forma atómica, creando la carpeta si no existe.
        /// </summary>
        /// <param name="token">Token en texto plano.</param>
        /// <exception cref="ArgumentNullException"><paramref name="token"/> es <c>null</c>.</exception>
        /// <exception cref="ArgumentException"><paramref name="token"/> es vacío o solo espacios.</exception>
        public void SetToken(string token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(token);

            string cipher = _encryptionService.Encrypt(token);
            string? directory = Path.GetDirectoryName(Path.GetFullPath(FilePath));
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, cipher, new UTF8Encoding(false));
                _fileGate.Wait();
                try
                {
                    ReplaceFile(temp, FilePath);
                }
                finally
                {
                    _fileGate.Release();
                }
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }

        /// <summary>
        /// Borra el archivo del token. Es idempotente: no falla si ya no existe.
        /// </summary>
        public void ClearToken()
        {
            _fileGate.Wait();
            try
            {
                File.Delete(FilePath);
            }
            catch (DirectoryNotFoundException)
            {
                // La carpeta no existe: no hay token que borrar.
            }
            finally
            {
                _fileGate.Release();
            }
        }

        /// <summary>
        /// Lee y descifra el token del archivo.
        /// </summary>
        /// <param name="cancellationToken">Token de cancelación del llamador.</param>
        /// <returns>El token, o <c>null</c> si el archivo no existe o está vacío.</returns>
        /// <exception cref="InvalidOperationException">
        /// El contenido no se puede descifrar (por ejemplo, lo cifró otro usuario). Vuelva a aprovisionarlo con
        /// <see cref="SetToken"/>. El mensaje no incluye el texto cifrado.
        /// </exception>
        public async ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string cipher;
            await _fileGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // FileShare.Delete permite que SetToken reemplace el archivo mientras se lee.
                using var stream = new FileStream(
                    FilePath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                cipher = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
            finally
            {
                _fileGate.Release();
            }

            cipher = cipher.Trim();
            if (cipher.Length == 0)
                return null;

            try
            {
                return _encryptionService.Decrypt(cipher);
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException || ex is ArgumentException)
            {
                // No se adjunta la excepción original: no debe filtrar datos del archivo.
                throw new InvalidOperationException(
                    "No se pudo descifrar el token almacenado. Vuelva a aprovisionarlo con SetToken.");
            }
        }

        private static void ReplaceFile(string source, string destination)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    File.Move(source, destination, overwrite: true);
                    return;
                }
                catch (Exception ex) when (attempt < ReplaceAttempts && (ex is IOException || ex is UnauthorizedAccessException))
                {
                    // Un lector de otro proceso (o un antivirus) puede bloquear el reemplazo unos instantes.
                    Thread.Sleep(10 * attempt);
                }
            }
        }
    }
}
