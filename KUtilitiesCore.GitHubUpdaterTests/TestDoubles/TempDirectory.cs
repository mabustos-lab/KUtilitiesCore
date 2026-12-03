namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Carpeta temporal propia de una prueba; se borra con todo su contenido al hacer <see cref="Dispose"/>.
    /// </summary>
    public sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KUtilsTests-" + Guid.NewGuid().ToString("N"));
        }

        /// <summary>Ruta de la carpeta (todavía no creada).</summary>
        public string Path { get; }

        /// <summary>Combina una ruta relativa con la carpeta.</summary>
        public string Combine(params string[] parts) => System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                    Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // Limpieza de mejor esfuerzo: no debe ocultar el resultado de la prueba.
            }
        }
    }
}
