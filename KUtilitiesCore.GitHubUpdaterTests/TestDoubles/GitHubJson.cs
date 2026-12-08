using System.Text.Json;

namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Fábrica de JSON con la forma de las respuestas de la API de releases de GitHub.
    /// </summary>
    public static class GitHubJson
    {
        /// <summary>Descripción de un asset para <see cref="Release"/>.</summary>
        public sealed record AssetSpec(string Name, long Id = 1, string? Url = null, string? BrowserDownloadUrl = null, long Size = 0);

        /// <summary>Crea el JSON de una release.</summary>
        public static string Release(
            string tag,
            bool prerelease = false,
            bool draft = false,
            DateTime? published = null,
            params AssetSpec[] assets)
        {
            DateTime when = published ?? new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
            var obj = new Dictionary<string, object?>
            {
                ["id"] = Math.Abs((long)tag.GetHashCode()) + 1,
                ["tag_name"] = tag,
                ["name"] = tag,
                ["body"] = "notas",
                ["draft"] = draft,
                ["prerelease"] = prerelease,
                ["created_at"] = when,
                ["published_at"] = when,
                ["assets"] = assets.Select(a => new Dictionary<string, object?>
                {
                    ["id"] = a.Id,
                    ["name"] = a.Name,
                    ["size"] = a.Size,
                    ["content_type"] = "application/octet-stream",
                    ["url"] = a.Url,
                    ["browser_download_url"] = a.BrowserDownloadUrl
                }).ToArray()
            };
            return JsonSerializer.Serialize(obj);
        }

        /// <summary>Une releases en un arreglo JSON.</summary>
        public static string List(params string[] releases) => "[" + string.Join(",", releases) + "]";
    }
}
