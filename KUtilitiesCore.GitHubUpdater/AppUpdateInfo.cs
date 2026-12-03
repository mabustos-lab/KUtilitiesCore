using KUtilitiesCore.GitHubUpdater.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using KUtilitiesCore.GitHubUpdater.Helpers;


#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#else

using Newtonsoft.Json;

#endif

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Implementa la información y lógica necesaria para gestionar la actualización de una
    /// aplicación desde GitHub. Permite distinguir entre diferentes canales de actualización (por
    /// ejemplo, QA y Producción), integrando la gestión de versiones a través de Releases de GitHub
    /// y facilitando la extensión a módulos adicionales como el reporte de errores.
    /// </summary>
    public sealed class AppUpdateInfo : IAppUpdateInfo
    {
        #region Fields

        /// <summary>
        /// Ruta del archivo donde se almacena la configuración.
        /// </summary>
        [JsonIgnore]
        private readonly string _filePath;

        /// <summary>
        /// Información del repositorio de GitHub asociada a la aplicación.
        /// </summary>
        private readonly GitHubRepositoryInfo _gitHub;

        #endregion Fields

        #region Constructors

        /// <summary>
        /// Inicializa una nueva instancia de <see cref="AppUpdateInfo"/>.
        /// </summary>
        /// <param name="filePath">
        /// Ruta del archivo de configuración. Si es vacío, se utiliza la ruta predeterminada.
        /// </param>
        /// <remarks>
        /// La configuración no contiene el token de GitHub: este se entrega con un
        /// <see cref="IGitHubTokenProvider"/> (por ejemplo, <see cref="InMemoryTokenProvider"/> o
        /// <see cref="EncryptedFileTokenProvider"/>). Por eso ya no se recibe un servicio de cifrado.
        /// </remarks>
        public AppUpdateInfo(string filePath = "")
        {
            UpdateChannel = string.Empty;
            AppVersion = string.Empty;
            AssetPattern = "*";

            if (string.IsNullOrEmpty(filePath))
                filePath = Path.Combine(
                    Path.GetTempPath(),
                    "KUtilitiesCore",
                    "GitHubRepositoryInfo.json");
            _filePath = filePath;

            _gitHub = new GitHubRepositoryInfo();
        }

        #endregion Constructors

        #region Properties

        /// <summary>
        /// Versión actual de la aplicación. Utilizada para comparar con la última release
        /// disponible en GitHub.
        /// </summary>
        public string AppVersion { get; set; }

        /// <summary>
        /// Patrón para filtrar los assets de la release de GitHub (por ejemplo, "*.zip", "Setup*.exe").
        /// Por defecto es "*".
        /// </summary>
        public string AssetPattern { get; set; }

        /// <summary>
        /// Información del repositorio de GitHub donde se gestionan las releases y otros módulos
        /// como el reporte de errores.
        /// </summary>
        public IGitHubRepositoryInfo GitHub => _gitHub;

        /// <summary>
        /// Canal de actualización actual (por ejemplo, "QA", "Production"). Permite seleccionar el
        /// flujo de releases adecuado según el entorno.
        /// </summary>
        public string UpdateChannel { get; set; }

        #endregion Properties

        #region Methods

        /// <summary>
        /// Guarda la configuración de actualización de la aplicación.
        /// </summary>
        public void SaveChanges()
        {
            if (string.IsNullOrWhiteSpace(_filePath))
                throw new InvalidOperationException("La ruta del archivo de configuración no está especificada.");

            string directory = Path.GetDirectoryName(_filePath)!;
            if (string.IsNullOrWhiteSpace(directory))
                throw new InvalidOperationException("No se pudo determinar el directorio del archivo de configuración.");
            string res = string.Empty;
            try
            {
                Directory.CreateDirectory(directory);
                res = Helpers.Utilities.ToJson(this);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ocurrio un problema al serializar la configuración: {ex.Message}");
                throw;
            }
            try
            {
                File.WriteAllText(_filePath, res, Encoding.UTF8);
            }
            catch (UnauthorizedAccessException ex)
            {
                Debug.WriteLine($"No se tienen permisos para escribir el archivo de configuración: {ex.Message}");
                throw;
            }
            catch (DirectoryNotFoundException ex)
            {
                Debug.WriteLine($"El directorio especificado para el archivo de configuración no existe: {ex.Message}");
                throw;
            }
            catch (IOException ex)
            {
                Debug.WriteLine($"Ocurrió un error de E/S al guardar el archivo de configuración: {ex.Message}");
                throw;
            }
        }

        private class AppUpdateInfoDTO
        {
            public string? AppVersion { get; set; }
            public string? AssetPattern { get; set; }
            public string? UpdateChannel { get; set; }
            public GitHubRepositoryInfoDTO? GitHub { get; set; }
        }

        /// <summary>
        /// Sección del repositorio tal como se lee del JSON. Ignora cualquier token heredado (2.x) y
        /// acepta la URL de la API con el nombre que escribía 2.x (<c>apI_URL</c>) o como <c>apiUrl</c>.
        /// </summary>
        private class GitHubRepositoryInfoDTO
        {
            public string? API_URL { get; set; }
            public string? ApiUrl { get; set; }
            public string? Owner { get; set; }
            public string? Repository { get; set; }
            public string[]? IssueLabels { get; set; }
        }

        /// <summary>
        /// Restaura la infomación establecida desde un objeto serializado en formato JSON
        /// </summary>
        /// <param name="json"></param>
        public void LoadJson(string json)
        {
            try
            {
                AppUpdateInfoDTO deserialized = Utilities.FromJson<AppUpdateInfoDTO>(json);
                AppVersion = deserialized.AppVersion ?? string.Empty;
                AssetPattern = deserialized.AssetPattern ?? "*";
                UpdateChannel = deserialized.UpdateChannel ?? string.Empty;

                if (deserialized.GitHub != null)
                {
                    string? apiUrl = !string.IsNullOrWhiteSpace(deserialized.GitHub.API_URL)
                        ? deserialized.GitHub.API_URL
                        : deserialized.GitHub.ApiUrl;
                    if (!string.IsNullOrWhiteSpace(apiUrl))
                        _gitHub.API_URL = apiUrl;
                    _gitHub.Repository = deserialized.GitHub.Repository ?? string.Empty;
                    _gitHub.IssueLabels = deserialized.GitHub.IssueLabels ?? _gitHub.IssueLabels;
                    _gitHub.Owner = deserialized.GitHub.Owner ?? string.Empty;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ocurrio un problema al deserializar el objeto: {ex.Message}");
                throw;
            }
        }

        #endregion Methods
    }
}