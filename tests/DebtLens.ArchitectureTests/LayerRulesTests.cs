using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using NetArchTest.Rules;
using Xunit;

namespace DebtLens.ArchitectureTests;

/// <summary>
/// Encodes AGENTS.md §5: Cli → Application → (Analysis|Reachability) → Core;
/// Formats/Workspace are infrastructure, reachable only from Application; Core depends on nothing of ours.
///
/// Roslyn drops PE metadata for a ProjectReference that no code actually uses, so neither IL-inspection
/// (NetArchTest) nor Assembly.GetReferencedAssemblies() sees an unused-but-present ProjectReference.
/// The authoritative check therefore parses the .csproj files themselves — it fails the moment a
/// forbidden &lt;ProjectReference&gt; is added, before anyone writes code that uses it.
/// </summary>
public class LayerRulesTests
{
    private const string CoreName = "DebtLens.Core";
    private const string RulesAbstractionsName = "DebtLens.Rules.Abstractions";
    private const string AnalysisName = "DebtLens.Analysis";
    private const string ReachabilityName = "DebtLens.Reachability";
    private const string FormatsName = "DebtLens.Formats";
    private const string WorkspaceName = "DebtLens.Workspace";
    private const string ApplicationName = "DebtLens.Application";
    private const string CliName = "DebtLens.Cli";
    private const string McpName = "DebtLens.Mcp";

    private static readonly Assembly CoreAssembly = typeof(global::DebtLens.Core.AssemblyMarker).Assembly;
    private static readonly Assembly AnalysisAssembly = typeof(global::DebtLens.Analysis.AssemblyMarker).Assembly;
    private static readonly Assembly ReachabilityAssembly = typeof(global::DebtLens.Reachability.AssemblyMarker).Assembly;
    private static readonly Assembly FormatsAssembly = typeof(global::DebtLens.Formats.AssemblyMarker).Assembly;
    private static readonly Assembly WorkspaceAssembly = typeof(global::DebtLens.Workspace.AssemblyMarker).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(global::DebtLens.Application.AssemblyMarker).Assembly;
    private static readonly Assembly RulesAbstractionsAssembly = typeof(global::DebtLens.Rules.Abstractions.AssemblyMarker).Assembly;
    private static readonly Assembly CliAssembly = typeof(global::DebtLens.Cli.Program).Assembly;
    private static readonly Assembly McpAssembly = typeof(global::DebtLens.Mcp.Program).Assembly;

    private static readonly string RepoRoot = FindRepoRoot();

    public static IEnumerable<object[]> LayerRules()
    {
        // project name -> allowed-to-reference set (DebtLens projects only)
        yield return [CoreName, Array.Empty<string>()];
        yield return [RulesAbstractionsName, new[] { CoreName }];
        yield return [AnalysisName, new[] { CoreName, RulesAbstractionsName }];
        yield return [ReachabilityName, new[] { CoreName }];
        yield return [FormatsName, new[] { CoreName }];
        yield return [WorkspaceName, new[] { CoreName }];
        yield return [ApplicationName, new[] { CoreName, RulesAbstractionsName, AnalysisName, ReachabilityName, FormatsName, WorkspaceName }];
        yield return [CliName, new[] { ApplicationName }];
        yield return [McpName, new[] { ApplicationName }];
    }

    [Theory]
    [MemberData(nameof(LayerRules))]
    public void Csproj_only_references_allowed_layers(string projectName, string[] allowed)
    {
        var csprojPath = Path.Combine(RepoRoot, "src", projectName, $"{projectName}.csproj");
        Assert.True(File.Exists(csprojPath), $"csproj not found: {csprojPath}");

        var doc = XDocument.Load(csprojPath);
        var referencedProjects = doc.Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(((string)e.Attribute("Include")!).Replace('\\', '/')))
            .ToArray();

        var forbidden = referencedProjects.Except(allowed).ToArray();

        Assert.True(
            forbidden.Length == 0,
            $"{projectName}.csproj references forbidden layer(s): {string.Join(", ", forbidden)}. Allowed: {string.Join(", ", allowed)}");
    }

    [Fact]
    public void Core_does_not_depend_on_any_other_DebtLens_assembly_by_IL_usage()
    {
        var result = Types.InAssembly(CoreAssembly)
            .Should()
            .NotHaveDependencyOnAny(RulesAbstractionsName, AnalysisName, ReachabilityName, FormatsName, WorkspaceName, ApplicationName, CliName)
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Cli_only_depends_on_Application_by_IL_usage()
    {
        var result = Types.InAssembly(CliAssembly)
            .Should()
            .NotHaveDependencyOnAny(CoreName, RulesAbstractionsName, AnalysisName, ReachabilityName, FormatsName, WorkspaceName)
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Mcp_only_depends_on_Application_by_IL_usage()
    {
        var result = Types.InAssembly(McpAssembly)
            .Should()
            .NotHaveDependencyOnAny(CoreName, RulesAbstractionsName, AnalysisName, ReachabilityName, FormatsName, WorkspaceName)
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void All_layer_assemblies_load_for_sanity()
    {
        Assert.NotNull(AnalysisAssembly);
        Assert.NotNull(ReachabilityAssembly);
        Assert.NotNull(FormatsAssembly);
        Assert.NotNull(WorkspaceAssembly);
        Assert.NotNull(ApplicationAssembly);
        Assert.NotNull(RulesAbstractionsAssembly);
    }

    private static string Describe(TestResult result) =>
        result.IsSuccessful
            ? string.Empty
            : "Violating types: " + string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>());

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        // tests/DebtLens.ArchitectureTests/LayerRulesTests.cs -> repo root is two levels up.
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", ".."));
    }
}
