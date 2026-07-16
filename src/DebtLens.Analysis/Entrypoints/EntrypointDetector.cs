using DebtLens.Analysis.SymbolIds;
using AnalysisOperationWalker = DebtLens.Analysis.Walkers.OperationWalker;
using DebtLens.Analysis.Walkers;
using DebtLens.Core.Graph;
using DebtLens.Core.Summary;
using CoreLocation = DebtLens.Core.Graph.Location;
using CoreAccessibility = DebtLens.Core.Graph.Accessibility;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.Entrypoints;

/// <summary>
/// Finds BFS roots for Reachability (skill §Reachability/mvp-cli.md §2.4 step 4): HTTP controllers +
/// minimal API, Program.Main/top-level statements, IHostedService/BackgroundService, test methods,
/// and public API of library projects. Also tags the keptBy:serialization heuristic (item 2: DTO type
/// in an HTTP endpoint's signature) while it already has the method symbol in hand.
///
/// Scope cuts documented in docs/limitations.md: MapGroup route-prefix nesting is not resolved (only
/// direct Map{Verb} calls); only a literal string route template is recognized, not an interpolated/
/// variable one; controller route-combination follows the common [Route]+[HttpVerb("template")]
/// convention, not ASP.NET Core's full attribute-routing token language.
/// </summary>
public static class EntrypointDetector
{
    private static readonly Dictionary<string, string> HttpVerbByAttributeName = new(StringComparer.Ordinal)
    {
        ["HttpGetAttribute"] = "GET",
        ["HttpPostAttribute"] = "POST",
        ["HttpPutAttribute"] = "PUT",
        ["HttpDeleteAttribute"] = "DELETE",
        ["HttpPatchAttribute"] = "PATCH",
        ["HttpHeadAttribute"] = "HEAD",
        ["HttpOptionsAttribute"] = "OPTIONS",
    };

    private static readonly Dictionary<string, string> MinimalApiVerbByMethodName = new(StringComparer.Ordinal)
    {
        ["MapGet"] = "GET",
        ["MapPost"] = "POST",
        ["MapPut"] = "PUT",
        ["MapDelete"] = "DELETE",
        ["MapPatch"] = "PATCH",
    };

    private static readonly string[] TestAttributeNames = ["FactAttribute", "TheoryAttribute", "TestAttribute", "TestMethodAttribute"];

    public static EntrypointDetectionResult Detect(
        IReadOnlyList<(string ProjectName, Compilation Compilation, ProjectKind Kind)> loadedProjects,
        string solutionDirectory)
    {
        var entrypoints = new List<Entrypoint>();
        var nodeTags = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var extraNodes = new List<Node>();
        var extraEdges = new List<Edge>();
        var warnings = new List<AnalysisWarning>();

        foreach (var (projectName, compilation, kind) in loadedProjects)
        {
            DetectPerProject(projectName, compilation, kind, solutionDirectory, entrypoints, nodeTags);
            ScanMinimalApi(projectName, compilation, solutionDirectory, entrypoints, nodeTags, extraNodes, extraEdges, warnings);

            var entryPoint = compilation.GetEntryPoint(CancellationToken.None);
            if (entryPoint is not null && SymbolIdGenerator.GetId(entryPoint) is { } mainId)
            {
                AddTag(nodeTags, mainId, "entrypoint:main");
                entrypoints.Add(new Entrypoint(mainId, EntrypointKind.Main, null));
            }
        }

        return new EntrypointDetectionResult(entrypoints, nodeTags, extraNodes, extraEdges, warnings);
    }

    private static void DetectPerProject(
        string projectName,
        Compilation compilation,
        ProjectKind projectKind,
        string solutionDirectory,
        List<Entrypoint> entrypoints,
        Dictionary<string, List<string>> nodeTags)
    {
        foreach (var type in EnumerateSourceTypes(compilation.Assembly.GlobalNamespace))
        {
            if (IsHostedService(type) && SymbolIdGenerator.GetId(type) is { } hostedId)
            {
                AddTag(nodeTags, hostedId, "entrypoint:hosted");
                entrypoints.Add(new Entrypoint(hostedId, EntrypointKind.Hosted, null));
            }

            if (projectKind == ProjectKind.Library && type.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public &&
                SymbolIdGenerator.GetId(type) is { } typeApiId)
            {
                AddTag(nodeTags, typeApiId, "entrypoint:public-api");
                entrypoints.Add(new Entrypoint(typeApiId, EntrypointKind.PublicApi, null));
            }

            var isController = IsController(type);
            var controllerRoutePrefix = isController ? BuildControllerRoutePrefix(type) : null;

            foreach (var member in type.GetMembers().OfType<IMethodSymbol>())
            {
                if (member.MethodKind != MethodKind.Ordinary || member.IsImplicitlyDeclared)
                {
                    continue;
                }

                if (isController && member.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public)
                {
                    DetectControllerAction(member, controllerRoutePrefix, nodeTags, entrypoints);
                }

                if (member.GetAttributes().Any(a => TestAttributeNames.Contains(a.AttributeClass?.Name)) &&
                    SymbolIdGenerator.GetId(member) is { } testId)
                {
                    AddTag(nodeTags, testId, "entrypoint:test");
                    entrypoints.Add(new Entrypoint(testId, EntrypointKind.Test, null));
                }

                if (projectKind == ProjectKind.Library &&
                    member.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public &&
                    type.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public &&
                    SymbolIdGenerator.GetId(member) is { } memberApiId)
                {
                    AddTag(nodeTags, memberApiId, "entrypoint:public-api");
                    entrypoints.Add(new Entrypoint(memberApiId, EntrypointKind.PublicApi, null));
                }
            }
        }
    }

    private static void DetectControllerAction(
        IMethodSymbol member, string? controllerRoutePrefix, Dictionary<string, List<string>> nodeTags, List<Entrypoint> entrypoints)
    {
        var verbAttribute = member.GetAttributes().FirstOrDefault(a => HttpVerbByAttributeName.ContainsKey(a.AttributeClass?.Name ?? string.Empty));
        if (verbAttribute is null)
        {
            return;
        }

        var verb = HttpVerbByAttributeName[verbAttribute.AttributeClass!.Name];
        var methodTemplate = verbAttribute.ConstructorArguments.Length > 0 ? verbAttribute.ConstructorArguments[0].Value as string : null;
        var route = CombineRoute(controllerRoutePrefix, methodTemplate);

        var id = SymbolIdGenerator.GetId(member);
        if (id is null)
        {
            return;
        }

        AddTag(nodeTags, id, "entrypoint:http");
        AddTag(nodeTags, id, $"http:{verb} {route}");
        entrypoints.Add(new Entrypoint(id, EntrypointKind.Http, $"{verb} {route}"));

        TagSerializationSignature(member, nodeTags);
    }

    private static void ScanMinimalApi(
        string projectName,
        Compilation compilation,
        string solutionDirectory,
        List<Entrypoint> entrypoints,
        Dictionary<string, List<string>> nodeTags,
        List<Node> extraNodes,
        List<Edge> extraEdges,
        List<AnalysisWarning> warnings)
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

                if (!MinimalApiVerbByMethodName.TryGetValue(invocation.TargetMethod.Name, out var verb) ||
                    !IsEndpointRouteBuilderReceiver(invocation.TargetMethod))
                {
                    continue;
                }

                // Operation.Arguments includes the receiver as element 0 when TargetMethod is in its
                // full static form (MethodKind != ReducedExtension) - which is what `app.MapGet(...)`
                // actually binds to for these ASP.NET Core extension methods (verified against the
                // real fixture; Roslyn does NOT always reduce instance-syntax extension calls).
                var argumentOffset = invocation.TargetMethod.MethodKind == MethodKind.ReducedExtension ? 0 : 1;
                if (invocation.Arguments.Length < argumentOffset + 2)
                {
                    continue;
                }

                if (invocation.Arguments[argumentOffset].Value is not ILiteralOperation { ConstantValue: { HasValue: true, Value: string route } })
                {
                    // Non-literal route template (interpolated/variable): not resolved in MVP - this
                    // endpoint is silently missing from entrypoints without the warning, so flag it
                    // (AGENTS.md §3: no silent skips) rather than dropping it quietly.
                    var site = SiteOf(invocationSyntax, solutionDirectory);
                    warnings.Add(new AnalysisWarning("DLW005", $"{verb} route template at {site?.File}:{site?.Line} is not a literal string; minimal-API endpoint not recorded."));
                    continue;
                }

                // The handler parameter is typed `Delegate`, so assigning a lambda/method-group to it
                // goes through an implicit IConversionOperation wrapping the actual delegate creation.
                var handlerValue = invocation.Arguments[argumentOffset + 1].Value;
                if (handlerValue is IConversionOperation conversion)
                {
                    handlerValue = conversion.Operand;
                }

                var routeText = $"{verb} {route}";

                if (handlerValue is IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda })
                {
                    var handlerId = SymbolIdGenerator.GetMinimalApiHandlerId(compilation.Assembly.Name, verb, route);
                    var site = SiteOf(invocationSyntax, solutionDirectory);
                    extraNodes.Add(new Node(
                        handlerId, NodeKind.Endpoint, routeText, null, projectName,
                        site is null ? [] : [site], ["entrypoint:http", $"http:{routeText}"],
                        ObsoleteInfo.NotObsolete, null, CoreAccessibility.Public, null));

                    var (edges, _, _) = AnalysisOperationWalker.WalkBody(lambda.Body, handlerId, solutionDirectory);
                    extraEdges.AddRange(edges);
                    entrypoints.Add(new Entrypoint(handlerId, EntrypointKind.Http, routeText));
                }
                else if (handlerValue is IDelegateCreationOperation { Target: IMethodReferenceOperation methodReference } &&
                         SymbolIdGenerator.GetId(methodReference.Method.OriginalDefinition) is { } handlerMethodId)
                {
                    AddTag(nodeTags, handlerMethodId, "entrypoint:http");
                    AddTag(nodeTags, handlerMethodId, $"http:{routeText}");
                    entrypoints.Add(new Entrypoint(handlerMethodId, EntrypointKind.Http, routeText));
                }
            }
        }
    }

    private static bool IsEndpointRouteBuilderReceiver(IMethodSymbol target)
    {
        const string EndpointRouteBuilder = "Microsoft.AspNetCore.Routing.IEndpointRouteBuilder";
        var receiverType = target.MethodKind == MethodKind.ReducedExtension
            ? target.ReceiverType
            : target.Parameters.FirstOrDefault()?.Type;
        return receiverType is not null &&
            (receiverType.ToDisplayString() == EndpointRouteBuilder || receiverType.AllInterfaces.Any(i => i.ToDisplayString() == EndpointRouteBuilder));
    }

    private static bool IsController(INamedTypeSymbol type)
    {
        if (type.GetAttributes().Any(a => a.AttributeClass?.Name == "ApiControllerAttribute"))
        {
            return true;
        }

        for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (baseType.Name is "ControllerBase" or "Controller")
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHostedService(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(i => i.ToDisplayString() == "Microsoft.Extensions.Hosting.IHostedService");

    private static string? BuildControllerRoutePrefix(INamedTypeSymbol controllerType)
    {
        var routeAttribute = controllerType.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == "RouteAttribute");
        if (routeAttribute is null || routeAttribute.ConstructorArguments.Length == 0 ||
            routeAttribute.ConstructorArguments[0].Value is not string template)
        {
            return null;
        }

        var controllerName = controllerType.Name.EndsWith("Controller", StringComparison.Ordinal)
            ? controllerType.Name[..^"Controller".Length]
            : controllerType.Name;
        return template.Replace("[controller]", controllerName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Method template starting with "/" is absolute (ignores the controller prefix); otherwise segments join with "/".</summary>
    private static string CombineRoute(string? prefix, string? methodTemplate)
    {
        if (!string.IsNullOrEmpty(methodTemplate) && methodTemplate.StartsWith('/'))
        {
            return methodTemplate;
        }

        var segments = new List<string>();
        if (!string.IsNullOrEmpty(prefix))
        {
            segments.Add(prefix.Trim('/'));
        }

        if (!string.IsNullOrEmpty(methodTemplate))
        {
            segments.Add(methodTemplate.Trim('/'));
        }

        return "/" + string.Join('/', segments.Where(s => s.Length > 0));
    }

    /// <summary>Skill §Reachability item 2: DTO type in an endpoint's parameter/return signature -&gt; keptBy:serialization, unwrapping Task/ActionResult/IEnumerable/IAsyncEnumerable/List/Nullable&lt;T&gt;.</summary>
    private static void TagSerializationSignature(IMethodSymbol method, Dictionary<string, List<string>> nodeTags)
    {
        var candidateTypes = UnwrapType(method.ReturnType)
            .Concat(method.Parameters.SelectMany(p => UnwrapType(p.Type)));

        foreach (var type in candidateTypes)
        {
            if (type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } named &&
                named.Locations.Any(l => l.IsInSource) &&
                SymbolIdGenerator.GetId(named.OriginalDefinition) is { } id)
            {
                AddTag(nodeTags, id, "keptBy:serialization");
            }
        }
    }

    private static IEnumerable<ITypeSymbol> UnwrapType(ITypeSymbol type)
    {
        var current = type;
        while (current is INamedTypeSymbol { IsGenericType: true } named && named.TypeArguments.Length == 1 &&
               named.Name is "Task" or "ActionResult" or "IEnumerable" or "IAsyncEnumerable" or "List" or "Nullable")
        {
            current = named.TypeArguments[0];
        }

        yield return current;
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateSourceTypes(INamespaceSymbol ns)
    {
        foreach (var type in ns.GetTypeMembers())
        {
            if (type.Locations.Any(l => l.IsInSource))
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
            if (nested.Locations.Any(l => l.IsInSource))
            {
                yield return nested;

                foreach (var deeper in EnumerateNestedTypes(nested))
                {
                    yield return deeper;
                }
            }
        }
    }

    private static void AddTag(Dictionary<string, List<string>> nodeTags, string id, string tag)
    {
        if (!nodeTags.TryGetValue(id, out var list))
        {
            list = [];
            nodeTags[id] = list;
        }

        if (!list.Contains(tag, StringComparer.Ordinal))
        {
            list.Add(tag);
        }
    }

    private static CoreLocation? SiteOf(SyntaxNode syntax, string solutionDirectory)
    {
        var lineSpan = syntax.SyntaxTree.GetLineSpan(syntax.Span);
        return new CoreLocation(SymbolWalker.RelativePath(syntax.SyntaxTree.FilePath, solutionDirectory), lineSpan.StartLinePosition.Line + 1);
    }
}
