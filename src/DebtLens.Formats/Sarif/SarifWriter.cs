using CoreComponent = DebtLens.Core.Graph.Component;
using CoreFeatureFlag = DebtLens.Core.Graph.FeatureFlag;
using CoreNode = DebtLens.Core.Graph.Node;
using CoreSatdFinding = DebtLens.Core.Graph.SatdFinding;
using SarifLocation = Microsoft.CodeAnalysis.Sarif.Location;
using Microsoft.CodeAnalysis.Sarif;

namespace DebtLens.Formats.Sarif;

/// <summary>
/// findings.sarif (skill §7, mvp-cli.md §2.4 step 8 - written alongside clfg.zip by every `analyze`
/// run, not by `dead-code`). Rules: DL0001 DeadCode, DL0002 ReachableOnlyFromTests, DL0003
/// ObsoleteWithConsumers, DL0004 CyclicDependency (ROADMAP-post-mvp.md 0.2), DL0005 Satd, DL0006
/// StaleEndpoint, DL0007 StaleFeatureFlag (ROADMAP-post-mvp.md 0.3/0.4). `result.properties.nodeId`
/// is the graph join key for the UI (skill §7).
///
/// Confidence/keep-tags/staleness-reasons come in as primitives (Confidence/StalenessFinding live in
/// DebtLens.Reachability, which Formats must not reference - Formats is infrastructure, reachable
/// only from Application per the layer rules; Application converts before calling this).
/// </summary>
public static class SarifWriter
{
    private const string ToolName = "debtlens";

    /// <summary>Used by `dead-code --format sarif`, which re-derives findings from the persisted graph rather than reading analyze's findings.sarif (see DeadCodeUseCase).</summary>
    public static string Serialize(
        string toolVersion,
        IReadOnlyList<SarifDeadCodeEntry> deadCode,
        IReadOnlyList<CoreNode> reachableOnlyFromTests,
        IReadOnlyList<SarifObsoleteEntry> obsoleteWithConsumers,
        IReadOnlyList<CoreComponent>? cycles = null,
        IReadOnlyList<CoreSatdFinding>? satdFindings = null,
        IReadOnlyList<SarifStaleEndpointEntry>? staleEndpoints = null,
        IReadOnlyList<CoreFeatureFlag>? featureFlags = null,
        IReadOnlyList<SarifCustomRuleEntry>? customRules = null)
    {
        var log = BuildLog(toolVersion, deadCode, reachableOnlyFromTests, obsoleteWithConsumers, cycles ?? [], satdFindings ?? [], staleEndpoints ?? [], featureFlags ?? [], customRules ?? []);
        using var stream = new MemoryStream();
        log.Save(stream);
        return StripBom(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
    }

    public static async Task WriteAsync(
        string path,
        string toolVersion,
        IReadOnlyList<SarifDeadCodeEntry> deadCode,
        IReadOnlyList<CoreNode> reachableOnlyFromTests,
        IReadOnlyList<SarifObsoleteEntry> obsoleteWithConsumers,
        IReadOnlyList<CoreComponent> cycles,
        IReadOnlyList<CoreSatdFinding> satdFindings,
        IReadOnlyList<SarifStaleEndpointEntry> staleEndpoints,
        IReadOnlyList<CoreFeatureFlag> featureFlags,
        IReadOnlyList<SarifCustomRuleEntry> customRules,
        CancellationToken cancellationToken)
    {
        var log = BuildLog(toolVersion, deadCode, reachableOnlyFromTests, obsoleteWithConsumers, cycles, satdFindings, staleEndpoints, featureFlags, customRules);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = $"{path}.tmp";
        if (File.Exists(tempPath))
        {
            File.Delete(tempPath);
        }

        // Sarif.Sdk's SarifLog.Save is synchronous; offloading keeps the pipeline's async shape
        // (skill §Conventions: whole pipeline async) without blocking the caller's thread. Save
        // writes a UTF-8 BOM, which isn't itself invalid SARIF/JSON but some strict JSON readers
        // choke on it - stripping it keeps findings.sarif consistent with CLFG's own "no BOM" rule.
        await Task.Run(() => log.Save(tempPath), cancellationToken).ConfigureAwait(false);
        await StripBomInPlaceAsync(tempPath, cancellationToken).ConfigureAwait(false);
        File.Move(tempPath, path, overwrite: true);
    }

    private static async Task StripBomInPlaceAsync(string path, CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        var bom = System.Text.Encoding.UTF8.GetPreamble();
        if (bytes.Length >= bom.Length && bytes.AsSpan(0, bom.Length).SequenceEqual(bom))
        {
            await File.WriteAllBytesAsync(path, bytes[bom.Length..], cancellationToken).ConfigureAwait(false);
        }
    }

    private static string StripBom(string content) => content.Length > 0 && content[0] == '﻿' ? content[1..] : content;

    private static SarifLog BuildLog(
        string toolVersion,
        IReadOnlyList<SarifDeadCodeEntry> deadCode,
        IReadOnlyList<CoreNode> reachableOnlyFromTests,
        IReadOnlyList<SarifObsoleteEntry> obsoleteWithConsumers,
        IReadOnlyList<CoreComponent> cycles,
        IReadOnlyList<CoreSatdFinding> satdFindings,
        IReadOnlyList<SarifStaleEndpointEntry> staleEndpoints,
        IReadOnlyList<CoreFeatureFlag> featureFlags,
        IReadOnlyList<SarifCustomRuleEntry> customRules)
    {
        var results = new List<Result>();

        foreach (var entry in deadCode)
        {
            var result = new Result
            {
                RuleId = "DL0001",
                Level = FailureLevel.Warning,
                Message = new Message { Text = $"'{entry.Node.Name}' appears unreachable from any known entry point ({entry.Confidence} confidence)." },
                Locations = [BuildLocation(entry.Node)],
            };
            result.SetProperty("nodeId", entry.Node.Id);
            result.SetProperty("confidence", entry.Confidence);
            result.SetProperty("keptBy", entry.KeptBy);
            results.Add(result);
        }

        foreach (var node in reachableOnlyFromTests)
        {
            var result = new Result
            {
                RuleId = "DL0002",
                Level = FailureLevel.Note,
                Message = new Message { Text = $"'{node.Name}' is reachable only from test code, not from any production entry point." },
                Locations = [BuildLocation(node)],
            };
            result.SetProperty("nodeId", node.Id);
            results.Add(result);
        }

        foreach (var entry in obsoleteWithConsumers)
        {
            var result = new Result
            {
                RuleId = "DL0003",
                Level = FailureLevel.Warning,
                Message = new Message { Text = $"'{entry.Node.Name}' is [Obsolete] but still has {entry.Consumers.Count} consumer(s): {string.Join(", ", entry.Consumers)}." },
                Locations = [BuildLocation(entry.Node)],
            };
            result.SetProperty("nodeId", entry.Node.Id);
            result.SetProperty("consumers", entry.Consumers);
            results.Add(result);
        }

        foreach (var component in cycles.Where(c => c.Level is DebtLens.Core.Graph.ComponentLevel.Type or DebtLens.Core.Graph.ComponentLevel.Project))
        {
            var result = new Result
            {
                RuleId = "DL0004",
                Level = FailureLevel.Warning,
                Message = new Message { Text = $"{component.Level} cycle: {string.Join(" -> ", component.Members)} -> (back to start)." },
                Locations = [],
            };
            result.SetProperty("componentId", component.Id);
            result.SetProperty("level", component.Level);
            result.SetProperty("members", component.Members);
            results.Add(result);
        }

        foreach (var finding in satdFindings)
        {
            var result = new Result
            {
                RuleId = "DL0005",
                Level = FailureLevel.Note,
                Message = new Message { Text = $"{finding.Pattern}: {finding.Text}" },
                Locations = [BuildLocation(finding.Location)],
            };
            if (finding.NodeId is not null)
            {
                result.SetProperty("nodeId", finding.NodeId);
            }

            result.SetProperty("pattern", finding.Pattern);
            results.Add(result);
        }

        foreach (var entry in staleEndpoints)
        {
            var result = new Result
            {
                RuleId = "DL0006",
                Level = FailureLevel.Warning,
                Message = new Message { Text = $"'{entry.Node.Name}' looks stale: {string.Join("; ", entry.Reasons)}." },
                Locations = [BuildLocation(entry.Node)],
            };
            result.SetProperty("nodeId", entry.Node.Id);
            result.SetProperty("reasons", entry.Reasons);
            results.Add(result);
        }

        foreach (var flag in featureFlags.Where(f => f.Verdict == DebtLens.Core.Graph.FeatureFlagVerdict.Constant))
        {
            var result = new Result
            {
                RuleId = "DL0007",
                Level = FailureLevel.Note,
                Message = new Message { Text = $"Feature flag '{flag.Name}' has the same value in every known environment - a candidate for deletion." },
                Locations = [],
            };
            result.SetProperty("flagName", flag.Name);
            result.SetProperty("environmentValues", flag.EnvironmentValues);
            result.SetProperty("gateNodeIds", flag.GateNodeIds);
            results.Add(result);
        }

        foreach (var finding in customRules)
        {
            var result = new Result
            {
                RuleId = finding.RuleId,
                Level = finding.Severity switch
                {
                    "Error" => FailureLevel.Error,
                    "Warning" => FailureLevel.Warning,
                    _ => FailureLevel.Note,
                },
                Message = new Message { Text = finding.Message },
                Locations = [],
            };
            if (finding.NodeId is not null)
            {
                result.SetProperty("nodeId", finding.NodeId);
            }

            results.Add(result);
        }

        var builtInRules = new List<ReportingDescriptor>
        {
            new() { Id = "DL0001", Name = "DeadCode", ShortDescription = new MultiformatMessageString { Text = "Symbol is unreachable from any known entry point." } },
            new() { Id = "DL0002", Name = "ReachableOnlyFromTests", ShortDescription = new MultiformatMessageString { Text = "Symbol is reachable only from test code." } },
            new() { Id = "DL0003", Name = "ObsoleteWithConsumers", ShortDescription = new MultiformatMessageString { Text = "[Obsolete] symbol still has active consumers." } },
            new() { Id = "DL0004", Name = "CyclicDependency", ShortDescription = new MultiformatMessageString { Text = "Type or project-level circular dependency." } },
            new() { Id = "DL0005", Name = "Satd", ShortDescription = new MultiformatMessageString { Text = "Self-admitted technical debt comment (TODO/FIXME/HACK/...)." } },
            new() { Id = "DL0006", Name = "StaleEndpoint", ShortDescription = new MultiformatMessageString { Text = "HTTP endpoint is statically isolated, has zero recent traffic, and was manually confirmed stale." } },
            new() { Id = "DL0007", Name = "StaleFeatureFlag", ShortDescription = new MultiformatMessageString { Text = "Feature flag has the same value in every known environment." } },
        };

        // Train 1.0 SDK: a custom IDebtRule's ReportingDescriptor isn't in the fixed built-in list
        // above - add one per distinct rule actually seen, so an unused custom rule never appears in
        // the tool-driver metadata.
        builtInRules.AddRange(customRules
            .Select(f => (f.RuleId, f.RuleName))
            .Distinct()
            .Select(r => new ReportingDescriptor { Id = r.RuleId, Name = r.RuleName }));

        var run = new Run
        {
            Tool = new Tool
            {
                Driver = new ToolComponent
                {
                    Name = ToolName,
                    Version = toolVersion,
                    InformationUri = new Uri("https://github.com/RatmirTech/DotDebtLens"),
                    Rules = builtInRules,
                },
            },
            Results = results,
        };

        return new SarifLog
        {
            Version = SarifVersion.Current,
            SchemaUri = SarifVersion.Current.ConvertToSchemaUri(),
            Runs = [run],
        };
    }

    private static SarifLocation BuildLocation(CoreNode node)
    {
        var site = node.Locations.Count > 0 ? node.Locations[0] : null;
        return site is null ? new SarifLocation() : BuildLocation(site);
    }

    private static SarifLocation BuildLocation(DebtLens.Core.Graph.Location site) => new()
    {
        PhysicalLocation = new PhysicalLocation
        {
            ArtifactLocation = new ArtifactLocation { Uri = new Uri(site.File, UriKind.Relative) },
            Region = new Region { StartLine = site.Line },
        },
    };
}

public sealed record SarifDeadCodeEntry(CoreNode Node, string Confidence, IReadOnlyList<string> KeptBy);

public sealed record SarifObsoleteEntry(CoreNode Node, IReadOnlyList<string> Consumers);

public sealed record SarifStaleEndpointEntry(CoreNode Node, IReadOnlyList<string> Reasons);

/// <summary>
/// ROADMAP-post-mvp.md train 1.0 SDK: one finding from a caller-registered `IDebtRule` (see
/// AnalyzeUseCase's `customRules` constructor param). Unlike DL0001-DL0007, the rule's
/// ReportingDescriptor isn't in the fixed built-in list - Formats builds one per distinct
/// (RuleId, RuleName) pair it actually sees, so an unused custom rule never appears in the SARIF
/// tool-driver metadata.
/// </summary>
public sealed record SarifCustomRuleEntry(string RuleId, string RuleName, string? NodeId, string Message, string Severity);
