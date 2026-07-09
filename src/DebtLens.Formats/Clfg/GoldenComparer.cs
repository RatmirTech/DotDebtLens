using System.IO.Compression;
using System.Text.Json;

namespace DebtLens.Formats.Clfg;

/// <summary>
/// Compares two clfg.zip files as golden-file equals-candidate (skill §10): every entry must match
/// byte-for-byte except manifest.json's analyzedAt/toolVersion/commit, which legitimately vary
/// between "the golden was captured" and "this CI run regenerated it".
/// </summary>
public static class GoldenComparer
{
    private static readonly string[] NormalizedManifestProperties = ["analyzedAt", "toolVersion", "commit"];

    public static IReadOnlyList<string> Compare(string goldenPath, string candidatePath)
    {
        using var golden = ZipFile.OpenRead(goldenPath);
        using var candidate = ZipFile.OpenRead(candidatePath);

        var goldenNames = golden.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToList();
        var candidateNames = candidate.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToList();

        var differences = new List<string>();

        if (!goldenNames.SequenceEqual(candidateNames))
        {
            differences.Add($"Entry list differs. Golden: [{string.Join(", ", goldenNames)}] Candidate: [{string.Join(", ", candidateNames)}]");
            return differences;
        }

        foreach (var name in goldenNames)
        {
            var goldenBytes = ReadBytes(golden, name);
            var candidateBytes = ReadBytes(candidate, name);

            if (name == "manifest.json")
            {
                var goldenNormalized = NormalizeManifest(goldenBytes);
                var candidateNormalized = NormalizeManifest(candidateBytes);
                if (goldenNormalized != candidateNormalized)
                {
                    differences.Add($"{name} differs (after normalizing analyzedAt/toolVersion/commit).");
                }
            }
            else if (!goldenBytes.SequenceEqual(candidateBytes))
            {
                differences.Add($"{name} differs byte-for-byte.");
            }
        }

        return differences;
    }

    private static byte[] ReadBytes(ZipArchive archive, string entryName)
    {
        using var stream = archive.GetEntry(entryName)!.Open();
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static string NormalizeManifest(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        var properties = document.RootElement.EnumerateObject()
            .Where(p => !NormalizedManifestProperties.Contains(p.Name, StringComparer.Ordinal))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => $"{p.Name}={p.Value.GetRawText()}");
        return string.Join(';', properties);
    }
}
