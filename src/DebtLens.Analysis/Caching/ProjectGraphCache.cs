using System.Text.Json;

namespace DebtLens.Analysis.Caching;

/// <summary>
/// Reads/writes one JSON file per project under `.debtlens/cache/` (skill §Performance). This is an
/// internal working file, not part of the CLFG public contract - deliberately plain reflection-based
/// System.Text.Json rather than the source-gen context Formats uses for clfg.zip, since Analysis must
/// not depend on DebtLens.Formats (layer rule) and this format owes nothing to external readers.
/// </summary>
public static class ProjectGraphCache
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Returns null on a miss, a key mismatch (stale/foreign entry), or a corrupt file - every case is just "walk this project fresh", never a crash.</summary>
    public static ProjectCacheEntry? TryLoad(string cacheDirectory, string projectName, string expectedKey)
    {
        var path = EntryPath(cacheDirectory, projectName);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var entry = JsonSerializer.Deserialize<ProjectCacheEntry>(File.ReadAllBytes(path), Options);
            return entry is not null && string.Equals(entry.Key, expectedKey, StringComparison.Ordinal) ? entry : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void Save(string cacheDirectory, ProjectCacheEntry entry)
    {
        Directory.CreateDirectory(cacheDirectory);
        var path = EntryPath(cacheDirectory, entry.ProjectName);
        var tempPath = $"{path}.tmp";
        File.WriteAllBytes(tempPath, JsonSerializer.SerializeToUtf8Bytes(entry, Options));
        File.Move(tempPath, path, overwrite: true);
    }

    private static string EntryPath(string cacheDirectory, string projectName) =>
        Path.Combine(cacheDirectory, $"{SanitizeFileName(projectName)}.json");

    private static string SanitizeFileName(string name)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }

        return name;
    }
}
