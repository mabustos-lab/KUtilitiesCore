using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace KUtilitiesCore.GitHubUpdater.Helpers
{
    /// <summary>
    /// Interpreta un archivo <c>SHA256SUMS.txt</c> con el formato de <c>sha256sum</c>:
    /// <c>&lt;64 hexadecimales&gt;&lt;espacio&gt;&lt;espacio o *&gt;&lt;nombre&gt;</c>.
    /// </summary>
    /// <remarks>
    /// Las líneas vacías o que no cumplen el formato se ignoran. Los nombres se buscan sin distinguir mayúsculas.
    /// Un nombre repetido con hashes distintos se trata como no listado, porque no se puede saber cuál es el válido.
    /// Los hashes se devuelven en minúsculas.
    /// </remarks>
    /// <example>
    /// <code>
    /// var sumas = Sha256SumsFile.Parse(textoDeSHA256SUMS);
    /// if (sumas.TryGetHash("Setup.msi", out string? hash))
    ///     Console.WriteLine(hash);
    /// </code>
    /// </example>
    public sealed class Sha256SumsFile
    {
        private static readonly Regex Line = new(
            @"^(?<hash>[0-9a-fA-F]{64}) [ *](?<name>.+)$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // Un valor null marca un nombre repetido con hashes distintos (ambiguo).
        private readonly Dictionary<string, string?> _hashes = new(StringComparer.OrdinalIgnoreCase);

        private Sha256SumsFile()
        {
        }

        /// <summary>
        /// Interpreta el contenido del archivo.
        /// </summary>
        /// <param name="content">Texto del archivo (admite saltos de línea <c>\n</c> o <c>\r\n</c> y BOM).</param>
        /// <returns>El archivo interpretado; vacío si no hay líneas válidas.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="content"/> es <c>null</c>.</exception>
        public static Sha256SumsFile Parse(string content)
        {
            ArgumentNullException.ThrowIfNull(content);

            var result = new Sha256SumsFile();
            foreach (string rawLine in content.TrimStart('﻿').Split('\n'))
            {
                Match match = Line.Match(rawLine.TrimEnd('\r'));
                if (!match.Success)
                    continue;

                string hash = match.Groups["hash"].Value.ToLowerInvariant();
                string name = match.Groups["name"].Value;

                if (!result._hashes.TryGetValue(name, out string? existing))
                    result._hashes[name] = hash;
                else if (existing != hash)
                    result._hashes[name] = null;
            }

            return result;
        }

        /// <summary>
        /// Busca el SHA-256 de un archivo por su nombre, sin distinguir mayúsculas.
        /// </summary>
        /// <param name="fileName">Nombre del asset.</param>
        /// <param name="sha256Hex">El hash en hexadecimal minúscula, o <c>null</c> si no está listado o es ambiguo.</param>
        /// <returns><c>true</c> si el archivo está listado con un único hash.</returns>
        public bool TryGetHash(string fileName, [NotNullWhen(true)] out string? sha256Hex)
        {
            sha256Hex = null;
            if (string.IsNullOrEmpty(fileName))
                return false;

            if (_hashes.TryGetValue(fileName, out string? hash) && hash != null)
            {
                sha256Hex = hash;
                return true;
            }

            return false;
        }
    }
}
