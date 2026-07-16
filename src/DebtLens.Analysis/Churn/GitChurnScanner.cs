using System.Diagnostics;

namespace DebtLens.Analysis.Churn;

/// <summary>File-level commit counts within three trailing windows (ROADMAP-post-mvp.md 0.3, NodeMetrics.churn{30,90,365}).</summary>
public sealed record FileChurn(int Changes30, int Changes90, int Changes365);

/// <summary>
/// Runs `git log --name-only` three times (one per window) against the solution's git working tree
/// and counts, per file, how many commits touched it. File-level, not line-level - see
/// NodeMetrics.Churn30 doc comment for why. Returns an empty map (never throws) when the solution
/// isn't inside a git working tree, or `git` isn't on PATH - churn is enrichment, not something
/// `analyze` should fail over.
/// </summary>
public static class GitChurnScanner
{
    private static readonly (string Label, int Days)[] Windows = [("30", 30), ("90", 90), ("365", 365)];

    public static async Task<IReadOnlyDictionary<string, FileChurn>> ScanAsync(string solutionDirectory, CancellationToken cancellationToken)
    {
        if (!await IsGitRepositoryAsync(solutionDirectory, cancellationToken).ConfigureAwait(false))
        {
            return new Dictionary<string, FileChurn>(StringComparer.Ordinal);
        }

        var counts = new Dictionary<string, int[]>(StringComparer.Ordinal);
        for (var i = 0; i < Windows.Length; i++)
        {
            var files = await RunGitLogNameOnlyAsync(solutionDirectory, Windows[i].Days, cancellationToken).ConfigureAwait(false);
            foreach (var file in files)
            {
                if (!counts.TryGetValue(file, out var perWindow))
                {
                    perWindow = new int[Windows.Length];
                    counts[file] = perWindow;
                }

                perWindow[i]++;
            }
        }

        return counts.ToDictionary(
            kvp => kvp.Key,
            kvp => new FileChurn(kvp.Value[0], kvp.Value[1], kvp.Value[2]),
            StringComparer.Ordinal);
    }

    private static async Task<bool> IsGitRepositoryAsync(string solutionDirectory, CancellationToken cancellationToken)
    {
        var (exitCode, _) = await RunGitAsync(solutionDirectory, "rev-parse --is-inside-work-tree", cancellationToken).ConfigureAwait(false);
        return exitCode == 0;
    }

    /// <summary>One line per (commit, touched file) pair - counting duplicates per commit is the point (a file touched twice in one commit still only counts once per commit, so dedupe within a commit boundary is intentionally NOT done here since `--name-only` already lists each file once per commit).</summary>
    private static async Task<IReadOnlyList<string>> RunGitLogNameOnlyAsync(string solutionDirectory, int days, CancellationToken cancellationToken)
    {
        // --relative: git log's paths are repo-root-relative by default, but Node.Locations[].File is
        // solution-directory-relative (SymbolWalker.RelativePath) - the solution can be a subdirectory
        // of the git repo, so without this the two would silently never match.
        var (exitCode, output) = await RunGitAsync(
            solutionDirectory, $"log --since={days}.days --name-only --relative --pretty=format:", cancellationToken).ConfigureAwait(false);

        if (exitCode != 0)
        {
            return [];
        }

        return output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Replace('\\', '/'))
            .ToList();
    }

    private static async Task<(int ExitCode, string Output)> RunGitAsync(string workingDirectory, string arguments, CancellationToken cancellationToken)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo("git", arguments)
                {
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                },
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return (process.ExitCode, output);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return (-1, string.Empty); // git not installed / not on PATH.
        }
    }
}
