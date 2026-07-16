using DebtLens.Analysis.Filtering;
using DebtLens.Analysis.Metrics;
using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;
using CoreLocation = DebtLens.Core.Graph.Location;
using Microsoft.CodeAnalysis;

namespace DebtLens.Analysis.Walkers;

/// <summary>
/// Emits type/method/property/field nodes for one project's compilation (skill §Walkers). Only
/// symbols with a source location are visited - metadata-only symbols (framework/NuGet types) never
/// get a node of their own; edges may still point at their (unresolvable) IDs, which is fine, the
/// format doesn't require every edge endpoint to have a matching node.
/// </summary>
public static class SymbolWalker
{
    public static IEnumerable<Node> Walk(Compilation compilation, string projectName, string solutionDirectory) =>
        WalkSymbols(compilation, projectName, solutionDirectory, [], includeSnippets: false).Select(x => x.Node);

    /// <summary>
    /// Exposes (Node, Symbol) pairs so GraphBuilder can drive OperationWalker over exactly the same
    /// walkable-member set used to build nodes, instead of re-implementing the type/member enumeration
    /// and risking the two falling out of sync. `excludeGlobs` (mvp-cli.md §2.3 `--exclude`) drops a
    /// type/member whose every source location matches at least one glob - a partial type with only
    /// some of its files excluded keeps the type node (conservative: don't lose real code).
    /// </summary>
    internal static IEnumerable<(Node Node, ISymbol Symbol)> WalkSymbols(
        Compilation compilation, string projectName, string solutionDirectory, IReadOnlyList<string> excludeGlobs, bool includeSnippets)
    {
        foreach (var type in EnumerateSourceTypes(compilation.Assembly.GlobalNamespace))
        {
            if (IsExcluded(type, solutionDirectory, excludeGlobs))
            {
                continue;
            }

            var typeId = SymbolIdGenerator.GetId(type);
            if (typeId is null)
            {
                continue;
            }

            yield return (BuildNode(type, typeId, declaringType: null, projectName, compilation, solutionDirectory, includeSnippets), type);

            foreach (var member in type.GetMembers())
            {
                if (!IsWalkableMember(member) || IsExcluded(member, solutionDirectory, excludeGlobs))
                {
                    continue;
                }

                var memberId = SymbolIdGenerator.GetId(member);
                if (memberId is null)
                {
                    continue;
                }

                yield return (BuildNode(member, memberId, typeId, projectName, compilation, solutionDirectory, includeSnippets), member);
            }
        }
    }

    private static bool IsExcluded(ISymbol symbol, string solutionDirectory, IReadOnlyList<string> excludeGlobs)
    {
        if (excludeGlobs.Count == 0)
        {
            return false;
        }

        var sourceLocations = symbol.Locations.Where(l => l.IsInSource).ToList();
        return sourceLocations.Count > 0 &&
            sourceLocations.All(l => GlobMatcher.IsMatch(RelativePath(l.SourceTree!.FilePath, solutionDirectory), excludeGlobs));
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateSourceTypes(INamespaceSymbol ns)
    {
        foreach (var type in ns.GetTypeMembers())
        {
            if (HasSourceLocation(type))
            {
                yield return type;

                foreach (var nested in EnumerateNestedTypes(type))
                {
                    yield return nested;
                }
            }
        }

        foreach (var childNamespace in ns.GetNamespaceMembers())
        {
            foreach (var type in EnumerateSourceTypes(childNamespace))
            {
                yield return type;
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateNestedTypes(INamedTypeSymbol type)
    {
        foreach (var nested in type.GetTypeMembers())
        {
            if (HasSourceLocation(nested))
            {
                yield return nested;

                foreach (var deeperNested in EnumerateNestedTypes(nested))
                {
                    yield return deeperNested;
                }
            }
        }
    }

    private static bool IsWalkableMember(ISymbol member)
    {
        if (member.IsImplicitlyDeclared || !HasSourceLocation(member))
        {
            return false;
        }

        return member switch
        {
            // Property get_X/set_X accessors are NOT walked as their own nodes: OperationWalker
            // already attributes reads/writes of a property to the PROPERTY symbol, not to its
            // accessor methods (skill §5's reads/writes semantics target the property, matching how
            // C# usage sites work - `obj.X = 1` is one IPropertyReferenceOperation on X, not a call to
            // set_X). A separate get_X/set_X node therefore structurally never receives an incoming
            // edge, regardless of real usage - it would always look "dead" in dead-code, even for an
            // actively-read/written property. The property node's own OperationWalker.Walk call
            // already covers explicit accessor bodies (MemberBodyLocator walks property.GetMethod/
            // SetMethod), so nothing is lost by not giving the accessors their own nodes.
            IMethodSymbol method => method.MethodKind is MethodKind.Ordinary or MethodKind.Constructor,
            IPropertySymbol => true,
            IFieldSymbol => true,
            _ => false,
        };
    }

    private static bool HasSourceLocation(ISymbol symbol) => symbol.Locations.Any(l => l.IsInSource);

    private static Node BuildNode(ISymbol symbol, string id, string? declaringType, string projectName, Compilation compilation, string solutionDirectory, bool includeSnippets)
    {
        var kind = symbol switch
        {
            INamedTypeSymbol => NodeKind.Type,
            IMethodSymbol => NodeKind.Method,
            IPropertySymbol => NodeKind.Property,
            IFieldSymbol => NodeKind.Field,
            _ => throw new ArgumentOutOfRangeException(nameof(symbol), symbol, "Unsupported symbol kind for a CLFG node."),
        };

        var locations = symbol.Locations
            .Where(l => l.IsInSource)
            .Select(l => new CoreLocation(
                RelativePath(l.SourceTree!.FilePath, solutionDirectory),
                l.GetLineSpan().StartLinePosition.Line + 1))
            .ToList();

        var metrics = kind is NodeKind.Method or NodeKind.Property ? ComputeMetrics(symbol, compilation) : null;

        return new Node(
            id,
            kind,
            symbol.Name,
            declaringType,
            projectName,
            locations,
            ComputeInlineKeepTags(symbol),
            GetObsoleteInfo(symbol),
            metrics,
            MapAccessibility(symbol.DeclaredAccessibility),
            includeSnippets ? BuildSnippet(symbol) : null,
            symbol.ContainingAssembly?.Name);
    }

    /// <summary>mvp-cli.md §2.3 `--snippets`: ±5 lines around the primary declaration, off by default for privacy (source code never leaves the machine unless explicitly opted in).</summary>
    private static string? BuildSnippet(ISymbol symbol)
    {
        var location = symbol.Locations.FirstOrDefault(l => l.IsInSource);
        if (location is null)
        {
            return null;
        }

        var sourceText = location.SourceTree!.GetText();
        var lineSpan = location.GetLineSpan();
        var startLine = Math.Max(0, lineSpan.StartLinePosition.Line - 5);
        var endLine = Math.Min(sourceText.Lines.Count - 1, lineSpan.EndLinePosition.Line + 5);

        var lines = new List<string>();
        for (var i = startLine; i <= endLine; i++)
        {
            lines.Add(sourceText.Lines[i].ToString());
        }

        return string.Join('\n', lines);
    }

    private static readonly string[] FrameworkKeepInterfaces =
    [
        "Microsoft.Extensions.Hosting.IHostedService",
        "Microsoft.AspNetCore.Http.IMiddleware",
        "Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck",
        "Microsoft.AspNetCore.Hosting.IStartupFilter",
    ];

    private static readonly string[] SerializationAttributeNames = ["DynamicallyAccessedMembersAttribute", "JsonSerializableAttribute"];

    /// <summary>
    /// Keep-heuristics computable from the symbol alone, without a solution-wide scan (skill
    /// §Reachability items 4/5/6): framework-interface implementation, generated partials,
    /// DynamicallyAccessedMembers/JsonSerializable attributes. Items 1-3 (typeof/nameof, DI
    /// registration, endpoint serialization) need cross-symbol/cross-project context and are computed
    /// separately by KeepHeuristicScanner/EntrypointDetector/DiResolver, then merged onto these nodes.
    /// </summary>
    private static List<string> ComputeInlineKeepTags(ISymbol symbol)
    {
        List<string>? tags = null;
        void Add(string tag) => (tags ??= []).Add(tag);

        if (symbol is INamedTypeSymbol namedType &&
            namedType.AllInterfaces.Any(i => FrameworkKeepInterfaces.Contains(i.ToDisplayString())))
        {
            Add("keptBy:framework");
        }

        if (symbol.GetAttributes().Any(a => SerializationAttributeNames.Contains(a.AttributeClass?.Name)))
        {
            Add("keptBy:serialization");
        }

        if (symbol.DeclaringSyntaxReferences.Any(r => r.SyntaxTree.FilePath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)) ||
            symbol.GetAttributes().Any(a => a.AttributeClass?.Name == "GeneratedCodeAttribute"))
        {
            Add("keptBy:generated");
        }

        return tags ?? [];
    }

    private static NodeMetrics ComputeMetrics(ISymbol symbol, Compilation compilation)
    {
        var loc = symbol.DeclaringSyntaxReferences
            .Select(r => r.GetSyntax())
            .Select(syntax => syntax.SyntaxTree.GetLineSpan(syntax.Span))
            .Sum(span => span.EndLinePosition.Line - span.StartLinePosition.Line + 1);

        var cyclomatic = 1;
        var operations = MemberBodyLocator.GetOperationRoots(symbol, compilation).ToList();
        if (operations.Count > 0)
        {
            // Multiple roots (partial members, get+set) each start their own "1 path" baseline;
            // fold them into one score by summing the branch contributions only, +1 overall baseline.
            cyclomatic = 1 + operations.Sum(op => CyclomaticComplexityCounter.Count(op) - 1);
        }

        return new NodeMetrics(loc == 0 ? null : loc, cyclomatic);
    }

    private static ObsoleteInfo GetObsoleteInfo(ISymbol symbol)
    {
        var attribute = symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == nameof(ObsoleteAttribute));
        if (attribute is null)
        {
            return ObsoleteInfo.NotObsolete;
        }

        var args = attribute.ConstructorArguments;
        var message = args.Length > 0 ? args[0].Value as string : null;
        var isError = args.Length > 1 && args[1].Value is true;

        return new ObsoleteInfo(IsObsolete: true, message, isError);
    }

    private static Core.Graph.Accessibility MapAccessibility(Microsoft.CodeAnalysis.Accessibility accessibility) => accessibility switch
    {
        Microsoft.CodeAnalysis.Accessibility.Public => Core.Graph.Accessibility.Public,
        Microsoft.CodeAnalysis.Accessibility.Private => Core.Graph.Accessibility.Private,
        // ProtectedOrInternal ("protected internal") folds into the broader Internal bucket;
        // ProtectedAndInternal ("private protected") folds into the narrower Protected bucket.
        // CLFG v1's accessibility is a fixed 4-value set (skill §3) with no room for C#'s two
        // combined-access forms - this mapping isn't specified by any skill text; see
        // docs/limitations.md for the human-review flag.
        Microsoft.CodeAnalysis.Accessibility.Internal or Microsoft.CodeAnalysis.Accessibility.ProtectedOrInternal => Core.Graph.Accessibility.Internal,
        Microsoft.CodeAnalysis.Accessibility.Protected or Microsoft.CodeAnalysis.Accessibility.ProtectedAndInternal => Core.Graph.Accessibility.Protected,
        _ => Core.Graph.Accessibility.Private,
    };

    /// <summary>File paths are relative to the solution directory, '/' separator (skill §3).</summary>
    internal static string RelativePath(string absolutePath, string solutionDirectory) =>
        Path.GetRelativePath(solutionDirectory, absolutePath).Replace('\\', '/');
}
