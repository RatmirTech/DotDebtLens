using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace DebtLens.Workspace;

/// <summary>
/// Multi-targeted SDK projects surface as one Roslyn Project per TFM, named "ProjectName(tfm)".
/// This groups them back by base name and picks one per group: the requested --tfm, or the
/// highest net6.0+ moniker when none is given (mvp-cli.md §2.3 default: "старший net8.0+").
/// </summary>
public static partial class TfmSelector
{
    public static (List<Project> Selected, List<ExcludedProjectInfo> Excluded) Select(
        IEnumerable<Project> projects, string? requestedTfm)
    {
        var selected = new List<Project>();
        var excluded = new List<ExcludedProjectInfo>();

        foreach (var group in projects.GroupBy(GetBaseName))
        {
            var candidates = group.ToList();
            if (candidates.Count == 1)
            {
                selected.Add(candidates[0]);
                continue;
            }

            var chosen = requestedTfm is not null
                ? candidates.FirstOrDefault(p => string.Equals(GetTfm(p.Name), requestedTfm, StringComparison.OrdinalIgnoreCase))
                : candidates.OrderByDescending(p => ParseNetVersion(GetTfm(p.Name))).FirstOrDefault();

            if (chosen is null)
            {
                excluded.Add(new ExcludedProjectInfo(
                    group.Key,
                    $"No build matches {(requestedTfm is null ? "any supported TFM" : $"--tfm {requestedTfm}")} among: {string.Join(", ", candidates.Select(p => GetTfm(p.Name)))}",
                    ExclusionReason.UnsupportedOrDuplicateTfm));
                continue;
            }

            selected.Add(chosen);

            foreach (var dropped in candidates.Where(p => p != chosen))
            {
                excluded.Add(new ExcludedProjectInfo(
                    group.Key,
                    $"Dropped {GetTfm(dropped.Name)} in favor of {GetTfm(chosen.Name)}",
                    ExclusionReason.UnsupportedOrDuplicateTfm));
            }
        }

        return (selected, excluded);
    }

    private static string GetBaseName(Project project) => TfmSuffixRegex().Replace(project.Name, string.Empty);

    private static string GetTfm(string projectName)
    {
        var match = TfmSuffixRegex().Match(projectName);
        return match.Success ? match.Groups[1].Value : projectName;
    }

    /// <summary>Highest net version wins; non-"netN.M" monikers (netstandard, netcoreapp, net48) sort last.</summary>
    private static Version ParseNetVersion(string tfm)
    {
        var match = NetVersionRegex().Match(tfm);
        return match.Success
            ? new Version(
                int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture))
            : new Version(0, 0);
    }

    [GeneratedRegex(@"\(([^)]+)\)$")]
    private static partial Regex TfmSuffixRegex();

    [GeneratedRegex(@"^net(\d+)\.(\d+)$")]
    private static partial Regex NetVersionRegex();
}
