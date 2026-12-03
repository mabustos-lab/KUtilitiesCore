using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace KUtilitiesCore.GitHubUpdater.Helpers
{
    /// <summary>
    /// Versión semántica (SemVer 2.0.0): <c>[v|V]MAJOR.MINOR.PATCH[-prerelease][+build]</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La precedencia sigue SemVer: una versión con prelanzamiento es menor que la misma sin él; los identificadores
    /// numéricos se comparan como números y son menores que los alfanuméricos, que se comparan en orden ordinal; los
    /// metadatos <c>+build</c> no intervienen en la comparación, la igualdad ni el código hash.
    /// </para>
    /// <para>
    /// Es distinta de <see cref="Version"/> y de <c>DefaultVersionParser</c>, que descartan el sufijo de prelanzamiento.
    /// Solo aceptan tres partes numéricas: <c>1.2</c> y <c>1.2.3.4</c> no son válidas.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var actual = SemanticVersion.Parse("1.2.3-rc.1");
    /// var nueva = SemanticVersion.Parse("v1.2.3");
    /// bool hayActualizacion = nueva &gt; actual;   // true: la versión final supera a su candidata
    ///
    /// if (SemanticVersion.TryParse("nightly-2026-11-30", out var v))
    ///     Console.WriteLine(v);                    // no se ejecuta: no es SemVer
    /// </code>
    /// </example>
    public sealed class SemanticVersion : IComparable<SemanticVersion>, IEquatable<SemanticVersion>
    {
        private const string Identifier = @"(?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*)";

        private static readonly Regex Grammar = new(
            @"^[vV]?(?<major>0|[1-9][0-9]*)\.(?<minor>0|[1-9][0-9]*)\.(?<patch>0|[1-9][0-9]*)" +
            @"(?:-(?<pre>" + Identifier + @"(?:\." + Identifier + @")*))?" +
            @"(?:\+(?<build>[0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?\z",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private SemanticVersion(int major, int minor, int patch, string preRelease, string build)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
            PreRelease = preRelease;
            Build = build;
        }

        /// <summary>Número mayor.</summary>
        public int Major { get; }

        /// <summary>Número menor.</summary>
        public int Minor { get; }

        /// <summary>Número de parche.</summary>
        public int Patch { get; }

        /// <summary>Identificadores de prelanzamiento (por ejemplo, <c>rc.1</c>); vacío si no hay.</summary>
        public string PreRelease { get; }

        /// <summary>Metadatos de compilación (por ejemplo, <c>build.7</c>); vacío si no hay. No intervienen en la comparación.</summary>
        public string Build { get; }

        /// <summary>Indica si la versión tiene identificadores de prelanzamiento.</summary>
        public bool IsPreRelease => PreRelease.Length > 0;

        /// <summary>
        /// Interpreta un texto como versión semántica.
        /// </summary>
        /// <param name="value">Texto con prefijo <c>v</c> opcional.</param>
        /// <returns>La versión interpretada.</returns>
        /// <exception cref="FormatException">El texto no es una versión semántica válida.</exception>
        public static SemanticVersion Parse(string value)
        {
            if (TryParse(value, out var result))
                return result;

            throw new FormatException(
                $"'{value}' no es una versión semántica válida (se espera X.Y.Z[-prelanzamiento][+compilación], con prefijo 'v' opcional).");
        }

        /// <summary>
        /// Intenta interpretar un texto como versión semántica sin lanzar excepciones.
        /// </summary>
        /// <param name="value">Texto a interpretar; puede ser <c>null</c>.</param>
        /// <param name="result">La versión, o <c>null</c> si el texto no es válido (incluido un número que desborda <see cref="int"/>).</param>
        /// <returns><c>true</c> si el texto es una versión semántica válida.</returns>
        public static bool TryParse(string? value, [NotNullWhen(true)] out SemanticVersion? result)
        {
            result = null;
            if (string.IsNullOrEmpty(value))
                return false;

            Match match = Grammar.Match(value);
            if (!match.Success)
                return false;

            if (!int.TryParse(match.Groups["major"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int major)
                || !int.TryParse(match.Groups["minor"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int minor)
                || !int.TryParse(match.Groups["patch"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int patch))
            {
                return false;
            }

            result = new SemanticVersion(major, minor, patch, match.Groups["pre"].Value, match.Groups["build"].Value);
            return true;
        }

        /// <inheritdoc />
        public int CompareTo(SemanticVersion? other)
        {
            if (other is null)
                return 1;

            int result = Major.CompareTo(other.Major);
            if (result != 0) return result;
            result = Minor.CompareTo(other.Minor);
            if (result != 0) return result;
            result = Patch.CompareTo(other.Patch);
            if (result != 0) return result;

            if (!IsPreRelease && !other.IsPreRelease) return 0;
            if (!IsPreRelease) return 1;
            if (!other.IsPreRelease) return -1;

            return ComparePreRelease(PreRelease, other.PreRelease);
        }

        /// <inheritdoc />
        public bool Equals(SemanticVersion? other)
            => other is not null && CompareTo(other) == 0;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is SemanticVersion other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
            => HashCode.Combine(Major, Minor, Patch, PreRelease);

        /// <summary>Texto normalizado, sin prefijo <c>v</c>: <c>X.Y.Z[-prelanzamiento][+compilación]</c>.</summary>
        public override string ToString()
        {
            string text = $"{Major}.{Minor}.{Patch}";
            if (IsPreRelease) text += "-" + PreRelease;
            if (Build.Length > 0) text += "+" + Build;
            return text;
        }

        /// <summary>Operador de igualdad por precedencia.</summary>
        public static bool operator ==(SemanticVersion? left, SemanticVersion? right)
            => left is null ? right is null : left.Equals(right);

        /// <summary>Operador de desigualdad por precedencia.</summary>
        public static bool operator !=(SemanticVersion? left, SemanticVersion? right) => !(left == right);

        /// <summary>Operador «menor que».</summary>
        public static bool operator <(SemanticVersion? left, SemanticVersion? right)
            => left is null ? right is not null : left.CompareTo(right) < 0;

        /// <summary>Operador «mayor que».</summary>
        public static bool operator >(SemanticVersion? left, SemanticVersion? right)
            => left is not null && left.CompareTo(right) > 0;

        /// <summary>Operador «menor o igual que».</summary>
        public static bool operator <=(SemanticVersion? left, SemanticVersion? right) => !(left > right);

        /// <summary>Operador «mayor o igual que».</summary>
        public static bool operator >=(SemanticVersion? left, SemanticVersion? right) => !(left < right);

        private static int ComparePreRelease(string left, string right)
        {
            string[] a = left.Split('.');
            string[] b = right.Split('.');
            int shared = Math.Min(a.Length, b.Length);

            for (int i = 0; i < shared; i++)
            {
                int result = CompareIdentifier(a[i], b[i]);
                if (result != 0) return result;
            }

            return a.Length.CompareTo(b.Length);
        }

        private static int CompareIdentifier(string left, string right)
        {
            bool leftNumeric = IsNumeric(left);
            bool rightNumeric = IsNumeric(right);

            if (leftNumeric && rightNumeric)
            {
                // Sin ceros a la izquierda (garantizado por la gramática): más dígitos = mayor valor.
                int byLength = left.Length.CompareTo(right.Length);
                return byLength != 0 ? byLength : string.CompareOrdinal(left, right);
            }

            if (leftNumeric) return -1;
            if (rightNumeric) return 1;
            return string.CompareOrdinal(left, right);
        }

        private static bool IsNumeric(string identifier)
        {
            foreach (char c in identifier)
            {
                if (c < '0' || c > '9') return false;
            }

            return identifier.Length > 0;
        }
    }
}
