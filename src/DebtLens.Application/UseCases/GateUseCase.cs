using System.Text.Json;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Reachability;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: `gate --policy policy.json`. Two independent gating modes, both can be
/// active at once: absolute thresholds (Max*) and ratchet (never regress vs. the last baseline). The
/// very first ratchet run has no baseline to compare against, so it always passes and writes one -
/// exactly like a code-coverage ratchet tool bootstrapping itself.
/// </summary>
public sealed class GateUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<GateResult> ExecuteAsync(GateRequest request, CancellationToken cancellationToken)
    {
        if (!File.Exists(request.PolicyPath))
        {
            return new GateResult(false, false, new GateMetrics(0, 0, 0, 0, []), [], false);
        }

        var policy = JsonSerializer.Deserialize<GatePolicy>(await File.ReadAllTextAsync(request.PolicyPath, cancellationToken).ConfigureAwait(false), JsonOptions)
            ?? new GatePolicy();

        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new GateResult(true, false, new GateMetrics(0, 0, 0, 0, []), [new GateCheck("input", false, $"no clfg.zip found at '{request.InputPath}'")], false);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);
        var metrics = ComputeMetrics(graph, policy.BannedPackages ?? []);

        var checks = new List<GateCheck>();
        AddThresholdCheck(checks, "maxDeadCodeHigh", policy.MaxDeadCodeHigh, metrics.DeadCodeHigh);
        AddThresholdCheck(checks, "maxDeadCodeMedium", policy.MaxDeadCodeMedium, metrics.DeadCodeMedium);
        AddThresholdCheck(checks, "maxCycles", policy.MaxCycles, metrics.Cycles);
        AddThresholdCheck(checks, "maxSatd", policy.MaxSatd, metrics.Satd);

        checks.Add(new GateCheck(
            "bannedPackages",
            metrics.BannedPackagesInUse.Count == 0,
            metrics.BannedPackagesInUse.Count == 0 ? "no banned package in use" : $"banned package(s) in use: {string.Join(", ", metrics.BannedPackagesInUse)}"));

        var baselineWritten = false;
        if (policy.Ratchet)
        {
            var baselinePath = BaselinePath(request.PolicyPath);
            var baseline = File.Exists(baselinePath)
                ? JsonSerializer.Deserialize<GateMetrics>(await File.ReadAllTextAsync(baselinePath, cancellationToken).ConfigureAwait(false), JsonOptions)
                : null;

            if (baseline is null)
            {
                await File.WriteAllTextAsync(baselinePath, JsonSerializer.Serialize(metrics, WriteJsonOptions), cancellationToken).ConfigureAwait(false);
                baselineWritten = true;
                checks.Add(new GateCheck("ratchet", true, "no baseline yet - this run's metrics were written as the new baseline"));
            }
            else
            {
                AddRatchetCheck(checks, "ratchet:deadCodeHigh", baseline.DeadCodeHigh, metrics.DeadCodeHigh);
                AddRatchetCheck(checks, "ratchet:deadCodeMedium", baseline.DeadCodeMedium, metrics.DeadCodeMedium);
                AddRatchetCheck(checks, "ratchet:cycles", baseline.Cycles, metrics.Cycles);
                AddRatchetCheck(checks, "ratchet:satd", baseline.Satd, metrics.Satd);
            }
        }

        var passed = checks.All(c => c.Passed);

        if (request.JunitOutputPath is not null)
        {
            await WriteJunitAsync(request.JunitOutputPath, checks, cancellationToken).ConfigureAwait(false);
        }

        return new GateResult(true, passed, metrics, checks, baselineWritten);
    }
    #pragma warning restore CA1822

    private static GateMetrics ComputeMetrics(ClfgGraph graph, IReadOnlyList<string> bannedPackages)
    {
        var deadCode = ReachabilityEngine.Compute(graph, "auto").DeadCode;
        var high = deadCode.Count(f => f.Confidence == Confidence.High);
        var medium = deadCode.Count(f => f.Confidence == Confidence.Medium);
        var cycles = graph.Components.Count(c => c.Level is ComponentLevel.Type or ComponentLevel.Project);
        var satd = graph.SatdFindings.Count;
        var bannedInUse = graph.Packages
            .Where(p => p.UsageCount > 0 && bannedPackages.Contains(p.Id, StringComparer.OrdinalIgnoreCase))
            .Select(p => p.Id)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        return new GateMetrics(high, medium, cycles, satd, bannedInUse);
    }

    private static void AddThresholdCheck(List<GateCheck> checks, string name, int? max, int actual)
    {
        if (max is null)
        {
            return;
        }

        checks.Add(new GateCheck(name, actual <= max, $"{actual} (max {max})"));
    }

    private static void AddRatchetCheck(List<GateCheck> checks, string name, int baseline, int actual)
    {
        checks.Add(new GateCheck(name, actual <= baseline, $"{actual} (baseline {baseline})"));
    }

    private static string BaselinePath(string policyPath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(policyPath));
        return string.IsNullOrEmpty(directory) ? "policy-baseline.json" : Path.Combine(directory, "policy-baseline.json");
    }

    private static async Task WriteJunitAsync(string path, List<GateCheck> checks, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var failures = checks.Count(c => !c.Passed);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"<testsuite name=\"debtlens-gate\" tests=\"{checks.Count}\" failures=\"{failures}\">");
        foreach (var check in checks)
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"  <testcase name=\"{System.Security.SecurityElement.Escape(check.Name)}\">");
            if (!check.Passed)
            {
                sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"<failure message=\"{System.Security.SecurityElement.Escape(check.Detail)}\" />");
            }

            sb.AppendLine("</testcase>");
        }

        sb.AppendLine("</testsuite>");
        await File.WriteAllTextAsync(path, sb.ToString(), cancellationToken).ConfigureAwait(false);
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions WriteJsonOptions = new() { WriteIndented = true };
}
