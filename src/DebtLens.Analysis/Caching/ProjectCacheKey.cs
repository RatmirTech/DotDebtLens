using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;

namespace DebtLens.Analysis.Caching;

/// <summary>
/// Skill §Performance: "ключ = SHA256(csproj + упорядоченные (path,hash) файлов + toolVersion +
/// schemaVersion)". A project's key changes the moment any of its own files, its csproj, or the tool/
/// schema version changes - a stale key is simply never matched by ProjectGraphCache.TryLoad, so
/// there's no separate invalidation pass to get wrong.
/// </summary>
public static class ProjectCacheKey
{
    public static string Compute(Project project, string toolVersion, string schemaVersion, IReadOnlyList<string> excludeGlobs, bool includeSnippets)
    {
        using var sha256 = SHA256.Create();
        using var stream = new MemoryStream();
        using (var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(toolVersion);
            writer.Write('\n');
            writer.Write(schemaVersion);
            writer.Write('\n');
            writer.Write(includeSnippets);
            writer.Write('\n');

            // --exclude changes which nodes a project should produce, so it's part of the key too -
            // otherwise re-running with a different --exclude on an unchanged project would silently
            // reuse a cache entry built under the old exclusion set.
            foreach (var glob in excludeGlobs.OrderBy(g => g, StringComparer.Ordinal))
            {
                writer.Write(glob);
                writer.Write('\n');
            }

            if (project.FilePath is not null && File.Exists(project.FilePath))
            {
                writer.Write(project.FilePath);
                writer.Write(':');
                writer.Write(HashFile(project.FilePath));
                writer.Write('\n');
            }

            foreach (var document in project.Documents.OrderBy(d => d.FilePath, StringComparer.Ordinal))
            {
                if (document.FilePath is null || !File.Exists(document.FilePath))
                {
                    continue;
                }

                writer.Write(document.FilePath);
                writer.Write(':');
                writer.Write(HashFile(document.FilePath));
                writer.Write('\n');
            }
        }

        stream.Position = 0;
        return Convert.ToHexString(sha256.ComputeHash(stream)).ToLowerInvariant();
    }

    private static string HashFile(string path)
    {
        using var sha256 = SHA256.Create();
        using var fileStream = File.OpenRead(path);
        return Convert.ToHexString(sha256.ComputeHash(fileStream)).ToLowerInvariant();
    }
}
