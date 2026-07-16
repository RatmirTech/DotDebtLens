using System.Text.Json;
using DebtLens.Analysis.SymbolIds;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.FeatureFlags;

/// <summary>One code site that gates on a named flag.</summary>
public sealed record FeatureFlagGate(string FlagName, string GateNodeId);

/// <summary>
/// ROADMAP-post-mvp.md 0.4: feature-flag detection. Two independent, honestly-scoped halves:
/// code gates (`IsEnabled("Name")`/`IsEnabledAsync("Name")` calls - the `Microsoft.FeatureManagement`
/// convention, matched by method name + string-literal argument so it works without that package
/// being a real dependency, same technique as MediatRLinker) and the appsettings matrix (does NOT
/// attempt dataflow analysis to find a flag check that's been assigned to a local variable and
/// branched on separately - see docs/limitations.md for why "branch kind:feature" from the roadmap
/// isn't attempted).
/// </summary>
public static class FeatureFlagScanner
{
    public static IReadOnlyList<FeatureFlagGate> ScanCodeGates(IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects)
    {
        var gates = new List<FeatureFlagGate>();

        foreach (var (_, compilation) in loadedProjects)
        {
            foreach (var tree in compilation.SyntaxTrees)
            {
                var model = compilation.GetSemanticModel(tree);
                foreach (var invocationSyntax in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (model.GetOperation(invocationSyntax) is not IInvocationOperation invocation)
                    {
                        continue;
                    }

                    if (invocation.TargetMethod.Name is not ("IsEnabled" or "IsEnabledAsync"))
                    {
                        continue;
                    }

                    var flagNameArgument = invocation.Arguments.FirstOrDefault(a => a.Parameter?.Type.SpecialType == SpecialType.System_String)?.Value;
                    if (flagNameArgument is not ILiteralOperation { ConstantValue: { HasValue: true, Value: string flagName } })
                    {
                        continue;
                    }

                    var gateNodeId = FindEnclosingMemberId(invocationSyntax, model);
                    if (gateNodeId is not null)
                    {
                        gates.Add(new FeatureFlagGate(flagName, gateNodeId));
                    }
                }
            }
        }

        return gates;
    }

    /// <summary>flagName -> (environment -> enabled), read from every appsettings*.json under the solution directory. "Default" is appsettings.json itself; "appsettings.Production.json" contributes to environment "Production" (standard ASP.NET Core convention).</summary>
    public static IReadOnlyDictionary<string, Dictionary<string, bool>> ScanAppsettingsMatrix(string solutionDirectory)
    {
        var matrix = new Dictionary<string, Dictionary<string, bool>>(StringComparer.Ordinal);
        if (!Directory.Exists(solutionDirectory))
        {
            return matrix;
        }

        foreach (var file in Directory.EnumerateFiles(solutionDirectory, "appsettings*.json", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var environment = DeriveEnvironment(Path.GetFileName(file));

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(File.ReadAllText(file));
            }
            catch (JsonException)
            {
                continue; // malformed appsettings file: skip, not a reason to fail the whole scan.
            }

            using (document)
            {
                if (!document.RootElement.TryGetProperty("FeatureManagement", out var section) &&
                    !document.RootElement.TryGetProperty("Features", out section))
                {
                    continue;
                }

                foreach (var flag in section.EnumerateObject())
                {
                    // A complex filter object (EnabledFor: [...]) can't be evaluated statically -
                    // its presence is treated as "on", since Microsoft.FeatureManagement only runs
                    // filters at all when the flag is conceptually enabled.
                    var enabled = flag.Value.ValueKind switch
                    {
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        JsonValueKind.Object => true,
                        _ => (bool?)null,
                    };

                    if (enabled is null)
                    {
                        continue;
                    }

                    if (!matrix.TryGetValue(flag.Name, out var perEnvironment))
                    {
                        perEnvironment = new Dictionary<string, bool>(StringComparer.Ordinal);
                        matrix[flag.Name] = perEnvironment;
                    }

                    perEnvironment[environment] = enabled.Value;
                }
            }
        }

        return matrix;
    }

    private static string DeriveEnvironment(string fileName)
    {
        // "appsettings.json" -> Default; "appsettings.Production.json" -> Production. prefix already
        // supplies the connecting dot - suffix must NOT repeat it, or the exact "appsettings.json"
        // case (empty middle) computes a slice length one short of zero and throws.
        const string prefix = "appsettings.";
        const string suffix = "json";
        if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            return "Default";
        }

        var middle = fileName[prefix.Length..^suffix.Length].Trim('.');
        return middle.Length == 0 ? "Default" : middle;
    }

    private static string? FindEnclosingMemberId(SyntaxNode node, SemanticModel model)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is MemberDeclarationSyntax)
            {
                var symbol = model.GetDeclaredSymbol(current);
                var id = symbol is not null ? SymbolIdGenerator.GetId(symbol.OriginalDefinition) : null;
                if (id is not null)
                {
                    return id;
                }
            }
        }

        return null;
    }
}
