using DebtLens.Analysis.SymbolIds;
using DebtLens.Analysis.Walkers;
using DebtLens.Core.Graph;
using DebtLens.Core.Summary;
using CoreLocation = DebtLens.Core.Graph.Location;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.Di;

/// <summary>
/// Scans IServiceCollection registration calls across all loaded projects (skill §DiResolver).
/// Supports: Add{Scoped,Singleton,Transient}&lt;TI,TImpl&gt;(), the &lt;TImpl&gt; self-registration
/// form, TryAdd* equivalents, and factory lambdas resolvable to a single `new TImpl(...)`/`return new
/// TImpl(...)`. Deliberately NOT supported (skill explicitly calls these "вне MVP" or defers them):
/// typeof(...) overloads, AddHttpClient, keyed services, Scrutor/Autofac - unresolved factories and
/// anything outside this list fall through to dispatch:any via InterfaceDispatchLinker, which keeps
/// the graph complete but less precise, exactly as the skill prescribes.
/// </summary>
public static class DiResolver
{
    private static readonly string[] LifetimeWords = ["Scoped", "Singleton", "Transient"];

    public static DiResolutionResult Build(
        IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects, string solutionDirectory)
    {
        var table = new Dictionary<string, List<DiRegistration>>(StringComparer.Ordinal);
        var stubNodes = new List<Node>();
        var warnings = new List<AnalysisWarning>();
        var registeredImplementationTypeIds = new HashSet<string>(StringComparer.Ordinal);
        var decorateCalls = new List<(ITypeSymbol InterfaceType, ITypeSymbol DecoratorType)>();

        foreach (var (projectName, compilation) in loadedProjects)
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

                    if (IsServiceCollectionRegistration(invocation.TargetMethod))
                    {
                        ProcessRegistration(invocation, projectName, solutionDirectory, table, stubNodes, warnings, registeredImplementationTypeIds);
                    }
                    else if (TryGetScrutorDecorateTypes(invocation.TargetMethod, out var interfaceType, out var decoratorType))
                    {
                        decorateCalls.Add((interfaceType, decoratorType));
                    }
                }
            }
        }

        // Applied after every registration from every project is collected: a decorator can wrap a
        // registration made in a different project than the one that calls .Decorate() (skill's
        // solution-wide DI resolution stance already applies here - see class doc).
        ApplyDecorators(decorateCalls, table);

        return new DiResolutionResult(table, stubNodes, warnings, registeredImplementationTypeIds);
    }

    /// <summary>ROADMAP-post-mvp.md 0.2 DI extensions: Scrutor's `services.Decorate&lt;TInterface, TDecorator&gt;()`.</summary>
    private static bool TryGetScrutorDecorateTypes(IMethodSymbol target, out ITypeSymbol interfaceType, out ITypeSymbol decoratorType)
    {
        interfaceType = null!;
        decoratorType = null!;
        if (target.Name != "Decorate" || target.TypeArguments.Length != 2)
        {
            return false;
        }

        var receiverType = target.MethodKind == MethodKind.ReducedExtension ? target.ReceiverType : target.Parameters.FirstOrDefault()?.Type;
        if (receiverType is null || !ImplementsServiceCollection(receiverType))
        {
            return false;
        }

        interfaceType = target.TypeArguments[0];
        decoratorType = target.TypeArguments[1];
        return true;
    }

    /// <summary>
    /// Single-level chain per interface method: each Decorate() call replaces the table entry with the
    /// decorator, folding the previous entry (and its own chain, for stacked decorators) into Chain.
    /// Restricted to exactly one prior registration on purpose - with 2+ alternatives (e.g. a
    /// feature-flag-conditional pair, as in the MultiImpl fixture), a single decorator method node
    /// can't faithfully represent "each alternative independently wrapped" in a graph keyed one node
    /// per method, and silently keeping only the first alternative would quietly drop the others from
    /// the graph. Left ungraded (falls through to the CHA/RTA fallback below) rather than risk that -
    /// see docs/limitations.md.
    /// </summary>
    private static void ApplyDecorators(
        IReadOnlyList<(ITypeSymbol InterfaceType, ITypeSymbol DecoratorType)> decorateCalls, Dictionary<string, List<DiRegistration>> table)
    {
        foreach (var (interfaceType, decoratorType) in decorateCalls)
        {
            foreach (var interfaceMethod in interfaceType.GetMembers().OfType<IMethodSymbol>())
            {
                var interfaceMethodId = SymbolIdGenerator.GetId(interfaceMethod);
                if (interfaceMethodId is null || !table.TryGetValue(interfaceMethodId, out var existing) || existing.Count != 1)
                {
                    continue; // no prior registration, or 2+ alternatives (see method doc): nothing safe to redirect.
                }

                var decoratorMethod = decoratorType is INamedTypeSymbol namedDecorator
                    ? namedDecorator.FindImplementationForInterfaceMember(interfaceMethod) as IMethodSymbol
                    : null;
                var decoratorMethodId = decoratorMethod is not null ? SymbolIdGenerator.GetId(decoratorMethod.OriginalDefinition) : null;
                if (decoratorMethodId is null)
                {
                    continue;
                }

                var previous = existing[0];
                List<string> chain = [previous.ImplementationMethodId, .. previous.Chain];
                var registrationText = $"Decorate<{interfaceType.ToDisplayString()}, {decoratorType.ToDisplayString()}>";

                table[interfaceMethodId] = [previous with { ImplementationMethodId = decoratorMethodId, Registration = registrationText, Chain = chain }];
            }
        }
    }

    private static bool IsServiceCollectionRegistration(IMethodSymbol target)
    {
        if (!target.Name.StartsWith("Add", StringComparison.Ordinal))
        {
            return false;
        }

        // TargetMethod is only in "reduced extension" form (where ReceiverType is the receiver's
        // type) for some call shapes; for a plain `builder.Services.AddScoped<TI,TImpl>()` it comes
        // through as the full static method, where ReceiverType is the extension class itself and
        // the real "this IServiceCollection" receiver is Parameters[0].
        var receiverType = target.MethodKind == MethodKind.ReducedExtension
            ? target.ReceiverType
            : target.Parameters.FirstOrDefault()?.Type;
        return receiverType is not null && ImplementsServiceCollection(receiverType);
    }

    private static bool ImplementsServiceCollection(ITypeSymbol type)
    {
        const string ServiceCollection = "Microsoft.Extensions.DependencyInjection.IServiceCollection";
        return type.ToDisplayString() == ServiceCollection || type.AllInterfaces.Any(i => i.ToDisplayString() == ServiceCollection);
    }

    private static void ProcessRegistration(
        IInvocationOperation invocation,
        string projectName,
        string solutionDirectory,
        Dictionary<string, List<DiRegistration>> table,
        List<Node> stubNodes,
        List<AnalysisWarning> warnings,
        HashSet<string> registeredImplementationTypeIds)
    {
        var target = invocation.TargetMethod;
        var lifetime = LifetimeWords.FirstOrDefault(w => target.Name.Contains(w, StringComparison.Ordinal));
        if (lifetime is null)
        {
            return;
        }

        if (target.Name.Contains("Keyed", StringComparison.Ordinal))
        {
            lifetime = $"Keyed:{ReadKeyArgument(invocation, target)}";
        }

        ITypeSymbol? interfaceType;
        ITypeSymbol? implementationType;
        switch (target.TypeArguments.Length)
        {
            case 2:
                interfaceType = target.TypeArguments[0];
                implementationType = target.TypeArguments[1];
                break;
            case 1:
                interfaceType = target.TypeArguments[0];
                implementationType = target.TypeArguments[0];
                break;
            default:
                // Non-generic Add*(this IServiceCollection, Type serviceType, Type implementationType)
                // overload: closed (non-generic) typeof(...) arguments are resolved below; an
                // open/unbound generic typeof(IFoo<>) argument still isn't (see class doc - falls
                // through to InterfaceDispatchLinker's CHA/RTA fallback with a lower certainty grade
                // instead of di-resolved, which is honest rather than wrong).
                ProcessTypeofRegistration(invocation, target, lifetime, solutionDirectory, table, registeredImplementationTypeIds);
                return;
        }

        var site = SiteOf(invocation.Syntax, solutionDirectory);
        var (conditional, condition) = DetectConditional(invocation.Syntax);
        var registrationText = DescribeRegistration(target.Name, interfaceType, implementationType, SymbolEqualityComparer.Default.Equals(interfaceType, implementationType));

        if (SymbolEqualityComparer.Default.Equals(interfaceType, implementationType))
        {
            AddImplementationTypeId(implementationType, registeredImplementationTypeIds);
            return; // self-registration: no interface indirection to redirect.
        }

        // Factory-lambda form: Add*<TI>(sp => ...) - implementationType above is just TI again (single
        // type-arg form), so re-resolve the real implementation from the lambda body.
        var factoryArgument = invocation.Arguments
            .Select(a => a.Value)
            .OfType<IDelegateCreationOperation>()
            .FirstOrDefault(d => d.Target is IAnonymousFunctionOperation);

        if (factoryArgument?.Target is IAnonymousFunctionOperation factory)
        {
            var resolvedImpl = ResolveFactoryTarget(factory.Body);
            if (resolvedImpl is null)
            {
                var stubId = $"{SymbolIdGenerator.GetId(interfaceType.OriginalDefinition)}#di-unresolved@{site?.File}:{site?.Line}";
                stubNodes.Add(new Node(stubId, NodeKind.Method, "<unresolved>", null, projectName, site is null ? [] : [site], ["di:unresolved"], ObsoleteInfo.NotObsolete, null, DebtLens.Core.Graph.Accessibility.Internal, null));
                warnings.Add(new AnalysisWarning("DLW001", $"Unresolved DI factory for {interfaceType.ToDisplayString()} at {site?.File}:{site?.Line}"));
                AddInterfaceRedirect(table, interfaceType, stubId, registrationText, site, lifetime, conditional, condition);
                return;
            }

            implementationType = resolvedImpl;
        }

        AddImplementationTypeId(implementationType, registeredImplementationTypeIds);

        foreach (var interfaceMethod in interfaceType.GetMembers().OfType<IMethodSymbol>())
        {
            var implMethod = implementationType is INamedTypeSymbol namedImpl
                ? namedImpl.FindImplementationForInterfaceMember(interfaceMethod) as IMethodSymbol
                : null;
            if (implMethod is null)
            {
                continue;
            }

            var interfaceMethodId = SymbolIdGenerator.GetId(interfaceMethod);
            var implMethodId = SymbolIdGenerator.GetId(implMethod.OriginalDefinition);
            if (interfaceMethodId is null || implMethodId is null)
            {
                continue;
            }

            AddRegistration(table, interfaceMethodId, new DiRegistration(implMethodId, registrationText, site, lifetime, conditional, condition));
        }
    }

    /// <summary>ROADMAP-post-mvp.md 0.2 DI extensions: keyed registrations take `object? serviceKey` as the first argument after the receiver. A non-literal key (a variable/expression) can't be rendered - "?" is an honest placeholder, not a resolved key, so call-site key matching stays out of scope (see docs/limitations.md).</summary>
    private static string ReadKeyArgument(IInvocationOperation invocation, IMethodSymbol target)
    {
        var argumentOffset = target.MethodKind == MethodKind.ReducedExtension ? 0 : 1;
        var keyArgument = invocation.Arguments.ElementAtOrDefault(argumentOffset)?.Value;
        return keyArgument is ILiteralOperation { ConstantValue: { HasValue: true, Value: { } value } } ? value.ToString() ?? "?" : "?";
    }

    /// <summary>ROADMAP-post-mvp.md 0.2 DI extensions: the non-generic `Add*(Type serviceType, Type implementationType)` overload, resolved when both arguments are closed (non-generic-open) `typeof(...)` expressions.</summary>
    private static void ProcessTypeofRegistration(
        IInvocationOperation invocation,
        IMethodSymbol target,
        string lifetime,
        string solutionDirectory,
        Dictionary<string, List<DiRegistration>> table,
        HashSet<string> registeredImplementationTypeIds)
    {
        var argumentOffset = target.MethodKind == MethodKind.ReducedExtension ? 0 : 1;
        var typeOperands = invocation.Arguments
            .Skip(argumentOffset)
            .Select(a => a.Value is IConversionOperation conversion ? conversion.Operand : a.Value)
            .OfType<ITypeOfOperation>()
            .Select(t => t.TypeOperand)
            .ToList();

        if (typeOperands.Count == 0)
        {
            return;
        }

        var interfaceType = typeOperands[0];
        var implementationType = typeOperands.Count > 1 ? typeOperands[1] : typeOperands[0];

        if (interfaceType is INamedTypeSymbol { IsUnboundGenericType: true } || implementationType is INamedTypeSymbol { IsUnboundGenericType: true })
        {
            return; // typeof(IFoo<>): open-generic registration, not resolved to method-level edges (see class doc).
        }

        AddImplementationTypeId(implementationType, registeredImplementationTypeIds);
        if (SymbolEqualityComparer.Default.Equals(interfaceType, implementationType))
        {
            return; // self-registration: no interface indirection to redirect.
        }

        var site = SiteOf(invocation.Syntax, solutionDirectory);
        var (conditional, condition) = DetectConditional(invocation.Syntax);
        var registrationText = DescribeRegistration(target.Name, interfaceType, implementationType, selfRegistration: false);

        foreach (var interfaceMethod in interfaceType.GetMembers().OfType<IMethodSymbol>())
        {
            var implMethod = implementationType is INamedTypeSymbol namedImpl
                ? namedImpl.FindImplementationForInterfaceMember(interfaceMethod) as IMethodSymbol
                : null;
            if (implMethod is null)
            {
                continue;
            }

            var interfaceMethodId = SymbolIdGenerator.GetId(interfaceMethod);
            var implMethodId = SymbolIdGenerator.GetId(implMethod.OriginalDefinition);
            if (interfaceMethodId is null || implMethodId is null)
            {
                continue;
            }

            AddRegistration(table, interfaceMethodId, new DiRegistration(implMethodId, registrationText, site, lifetime, conditional, condition));
        }
    }

    private static void AddImplementationTypeId(ITypeSymbol implementationType, HashSet<string> registeredImplementationTypeIds)
    {
        var id = SymbolIdGenerator.GetId(implementationType.OriginalDefinition);
        if (id is not null)
        {
            registeredImplementationTypeIds.Add(id);
        }
    }

    private static void AddInterfaceRedirect(
        Dictionary<string, List<DiRegistration>> table, ITypeSymbol interfaceType, string targetId,
        string registrationText, CoreLocation? site, string lifetime, bool conditional, string? condition)
    {
        foreach (var interfaceMethod in interfaceType.GetMembers().OfType<IMethodSymbol>())
        {
            var interfaceMethodId = SymbolIdGenerator.GetId(interfaceMethod);
            if (interfaceMethodId is null)
            {
                continue;
            }

            AddRegistration(table, interfaceMethodId, new DiRegistration(targetId, registrationText, site, lifetime, conditional, condition));
        }
    }

    private static void AddRegistration(Dictionary<string, List<DiRegistration>> table, string key, DiRegistration registration)
    {
        if (!table.TryGetValue(key, out var list))
        {
            list = [];
            table[key] = list;
        }

        list.Add(registration);
    }

    /// <summary>Skill §DiResolver: resolvable only if the factory body is a single `new T(...)` or `return new T(...)`.</summary>
    private static ITypeSymbol? ResolveFactoryTarget(IOperation? body)
    {
        var creation = body switch
        {
            IObjectCreationOperation direct => direct,
            IBlockOperation { Operations: [IReturnOperation { ReturnedValue: IObjectCreationOperation returned }] } => returned,
            _ => null,
        };

        return creation?.Type;
    }

    private static string DescribeRegistration(string methodName, ITypeSymbol interfaceType, ITypeSymbol implementationType, bool selfRegistration) =>
        selfRegistration
            ? $"{methodName}<{implementationType.ToDisplayString()}>"
            : $"{methodName}<{interfaceType.ToDisplayString()}, {implementationType.ToDisplayString()}>";

    /// <summary>Skill §DiResolver: climb syntax ancestors to the containing method body; If/ConditionalExpression -> conditional=true.</summary>
    private static (bool Conditional, string? Condition) DetectConditional(SyntaxNode syntax)
    {
        for (var node = syntax.Parent; node is not null; node = node.Parent)
        {
            if (node is IfStatementSyntax ifStatement)
            {
                return (true, Truncate(ifStatement.Condition.ToString()));
            }

            if (node is ConditionalExpressionSyntax conditionalExpression)
            {
                return (true, Truncate(conditionalExpression.Condition.ToString()));
            }

            if (node is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                break;
            }
        }

        return (false, null);
    }

    private static string Truncate(string text) => text.Length > 200 ? text[..200] : text;

    private static CoreLocation? SiteOf(SyntaxNode syntax, string solutionDirectory)
    {
        var lineSpan = syntax.SyntaxTree.GetLineSpan(syntax.Span);
        return new CoreLocation(SymbolWalker.RelativePath(syntax.SyntaxTree.FilePath, solutionDirectory), lineSpan.StartLinePosition.Line + 1);
    }
}
