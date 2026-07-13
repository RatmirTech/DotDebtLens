using System.Text.Json;

namespace DebtLens.Analysis.Packages;

/// <summary>One NuGet package as declared in a project's restored `obj/project.assets.json`.</summary>
public sealed record PackageAssetsEntry(string Id, string Version, bool Transitive, IReadOnlyList<string> AssemblyNames);

/// <summary>
/// Reads the NuGet restore output (`obj/project.assets.json`) that MSBuild already produced before
/// Roslyn could open the project (ROADMAP-post-mvp.md 0.2 item 1) - this is the one artifact that
/// already has direct-vs-transitive and package-to-assembly resolved, with no need to shell out to
/// `dotnet list package` or re-implement NuGet's own resolution. Parsed as loose JsonDocument rather
/// than a strongly-typed model: the file's shape is NuGet's own internal format, not a contract this
/// project owns, and only a handful of properties are ever read.
/// </summary>
public static class PackageAssetsReader
{
    /// <summary>Null if the project was never restored (no obj/project.assets.json) or the file can't be parsed - callers treat that exactly like "this project contributes no packages", never a hard failure.</summary>
    public static IReadOnlyList<PackageAssetsEntry>? Read(string projectDirectory)
    {
        var path = Path.Combine(projectDirectory, "obj", "project.assets.json");
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            var root = document.RootElement;
            if (!root.TryGetProperty("targets", out var targets))
            {
                return null;
            }

            var target = SelectTarget(targets);
            if (target is null)
            {
                return null;
            }

            var directIds = ReadDirectPackageIds(root);
            var results = new List<PackageAssetsEntry>();

            foreach (var package in target.Value.EnumerateObject())
            {
                if (!package.Value.TryGetProperty("type", out var typeProperty) || typeProperty.GetString() != "package")
                {
                    continue; // "project" entries are ProjectReferences to sibling projects, not NuGet packages.
                }

                var slash = package.Name.IndexOf('/');
                if (slash < 0)
                {
                    continue;
                }

                var id = package.Name[..slash];
                var version = package.Name[(slash + 1)..];

                var assemblyNames = new List<string>();
                if (package.Value.TryGetProperty("compile", out var compile))
                {
                    CollectAssemblyNames(compile, assemblyNames);
                }

                if (assemblyNames.Count == 0 && package.Value.TryGetProperty("runtime", out var runtime))
                {
                    CollectAssemblyNames(runtime, assemblyNames);
                }

                results.Add(new PackageAssetsEntry(id, version, Transitive: !directIds.Contains(id), assemblyNames));
            }

            return results;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>project.frameworks.{tfm}.dependencies lists exactly the top-level PackageReference items this project declares - everything else resolved for the target is transitive.</summary>
    private static HashSet<string> ReadDirectPackageIds(JsonElement root)
    {
        var directIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("project", out var project) || !project.TryGetProperty("frameworks", out var frameworks))
        {
            return directIds;
        }

        foreach (var framework in frameworks.EnumerateObject())
        {
            if (!framework.Value.TryGetProperty("dependencies", out var dependencies))
            {
                continue;
            }

            foreach (var dependency in dependencies.EnumerateObject())
            {
                directIds.Add(dependency.Name);
            }
        }

        return directIds;
    }

    /// <summary>Target keys are "{tfm}" or RID-qualified "{tfm}/{rid}" for self-contained publishes - prefer the plain (RID-less) one, deterministically the first by document order otherwise.</summary>
    private static JsonElement? SelectTarget(JsonElement targets)
    {
        JsonElement? withoutRid = null;
        JsonElement? any = null;
        foreach (var target in targets.EnumerateObject())
        {
            any ??= target.Value;
            if (!target.Name.Contains('/', StringComparison.Ordinal))
            {
                withoutRid ??= target.Value;
            }
        }

        return withoutRid ?? any;
    }

    private static void CollectAssemblyNames(JsonElement compileOrRuntimeDict, List<string> into)
    {
        foreach (var entry in compileOrRuntimeDict.EnumerateObject())
        {
            if (!entry.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                continue; // e.g. the "lib/net8.0/_._" placeholder NuGet uses for "no compile-time asset".
            }

            var assemblyName = Path.GetFileNameWithoutExtension(entry.Name);
            if (assemblyName.Length > 0)
            {
                into.Add(assemblyName);
            }
        }
    }
}
