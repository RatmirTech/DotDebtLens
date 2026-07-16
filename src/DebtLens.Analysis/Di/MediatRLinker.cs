using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;
using DebtLens.Rules.Abstractions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.Di;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: the first dispatch linker outside DI itself - `mediator.Send(request)` ->
/// `IRequestHandler&lt;TRequest,TResponse&gt;.Handle`, `mediator.Publish(notification)` -> every
/// `INotificationHandler&lt;TNotification&gt;.Handle` (fan-out is normal for Publish, not a precision
/// loss the way it is for interface dispatch). Scoped to the generic `IRequest&lt;TResponse&gt;` form
/// only - MediatR's older non-generic `IRequestHandler&lt;TRequest&gt;` (no response) was removed in
/// MediatR 9+ in favor of `TResponse = Unit`, and isn't resolved here (see docs/limitations.md).
/// Pipeline behaviors (`IPipelineBehavior&lt;,&gt;`) are not modeled - see docs/limitations.md.
///
/// Train 1.0: the reference implementation of the <see cref="IDispatchLinker"/> SDK extension point -
/// this used to be a hardcoded static call in `AnalyzeUseCase`; it is now just the first entry in the
/// linker list that use case iterates (see its constructor), the same mechanism a third-party linker
/// would register through.
/// </summary>
public sealed class MediatRLinker : IDispatchLinker
{
    public async Task<IReadOnlyList<Edge>> LinkAsync(
        Solution solution,
        IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects,
        CancellationToken cancellationToken)
    {
        var newEdges = new List<Edge>();

        foreach (var (_, compilation) in loadedProjects)
        {
            var requestHandlerDefinition = compilation.GetTypeByMetadataName("MediatR.IRequestHandler`2");
            var notificationHandlerDefinition = compilation.GetTypeByMetadataName("MediatR.INotificationHandler`1");
            if (requestHandlerDefinition is null && notificationHandlerDefinition is null)
            {
                continue; // this project doesn't reference MediatR at all.
            }

            foreach (var tree in compilation.SyntaxTrees)
            {
                var model = compilation.GetSemanticModel(tree);
                foreach (var invocationSyntax in tree.GetRoot(cancellationToken).DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (model.GetOperation(invocationSyntax, cancellationToken) is not IInvocationOperation invocation)
                    {
                        continue;
                    }

                    var target = invocation.TargetMethod;
                    if (target.Name is not ("Send" or "Publish") || !IsMediatorReceiver(invocation))
                    {
                        continue;
                    }

                    var callerId = FindEnclosingMemberId(invocationSyntax, model);
                    var messageType = ResolveMessageType(invocation);
                    if (callerId is null || messageType is null)
                    {
                        continue;
                    }

                    var edges = target.Name == "Send"
                        ? await LinkSendAsync(solution, compilation, requestHandlerDefinition, callerId, messageType, cancellationToken).ConfigureAwait(false)
                        : await LinkPublishAsync(solution, notificationHandlerDefinition, callerId, messageType, cancellationToken).ConfigureAwait(false);

                    newEdges.AddRange(edges);
                }
            }
        }

        return newEdges;
    }

    /// <summary>
    /// Send/Publish are plain instance interface methods in MediatR (not extension methods like
    /// IServiceCollection's Add*/Decorate), so the receiver is simply the invocation's own Instance
    /// operand - no ReducedExtension/parameter-0 special-casing needed (that pattern is specific to
    /// `this T` extension methods elsewhere in this file's sibling linkers).
    /// </summary>
    private static bool IsMediatorReceiver(IInvocationOperation invocation)
    {
        var receiverType = invocation.Instance?.Type;
        if (receiverType is null)
        {
            return false;
        }

        var displayString = receiverType.ToDisplayString();
        return displayString is "MediatR.IMediator" or "MediatR.ISender" or "MediatR.IPublisher" ||
            receiverType.AllInterfaces.Any(i => i.ToDisplayString() is "MediatR.IMediator" or "MediatR.ISender" or "MediatR.IPublisher");
    }

    /// <summary>The request/notification object's static type - from the first non-CancellationToken argument, unwrapping an implicit conversion (covers both `Send(new Foo())` and `Send(existingFooVariable)`).</summary>
    private static ITypeSymbol? ResolveMessageType(IInvocationOperation invocation)
    {
        var argument = invocation.Arguments.FirstOrDefault(a => a.Parameter?.Type.ToDisplayString() != "System.Threading.CancellationToken")?.Value;
        if (argument is IConversionOperation conversion)
        {
            argument = conversion.Operand;
        }

        return argument?.Type;
    }

    private static async Task<IReadOnlyList<Edge>> LinkSendAsync(
        Solution solution, Compilation compilation, INamedTypeSymbol? requestHandlerDefinition, string callerId, ITypeSymbol messageType, CancellationToken cancellationToken)
    {
        if (requestHandlerDefinition is null)
        {
            return [];
        }

        var responseType = messageType.AllInterfaces
            .FirstOrDefault(i => i.ToDisplayString().StartsWith("MediatR.IRequest<", StringComparison.Ordinal))
            ?.TypeArguments.FirstOrDefault();
        if (responseType is null)
        {
            return []; // not a generic IRequest<TResponse> - see class doc.
        }

        var closedHandlerInterface = requestHandlerDefinition.Construct(messageType, responseType);
        var handleMethod = closedHandlerInterface.GetMembers("Handle").OfType<IMethodSymbol>().FirstOrDefault();
        if (handleMethod is null)
        {
            return [];
        }

        var implementations = await SymbolFinder.FindImplementationsAsync(closedHandlerInterface, solution, cancellationToken: cancellationToken).ConfigureAwait(false);
        var edges = new List<Edge>();
        foreach (var implementation in implementations.OfType<INamedTypeSymbol>())
        {
            var implMethod = implementation.FindImplementationForInterfaceMember(handleMethod) as IMethodSymbol;
            var implMethodId = implMethod is not null ? SymbolIdGenerator.GetId(implMethod.OriginalDefinition) : null;
            if (implMethodId is not null)
            {
                edges.Add(new Edge(callerId, implMethodId, EdgeKind.Calls, null, [], null, ["mediator:send"], EdgeCertainty.Rta));
            }
        }

        return edges;
    }

    private static async Task<IReadOnlyList<Edge>> LinkPublishAsync(
        Solution solution, INamedTypeSymbol? notificationHandlerDefinition, string callerId, ITypeSymbol messageType, CancellationToken cancellationToken)
    {
        if (notificationHandlerDefinition is null)
        {
            return [];
        }

        var closedHandlerInterface = notificationHandlerDefinition.Construct(messageType);
        var handleMethod = closedHandlerInterface.GetMembers("Handle").OfType<IMethodSymbol>().FirstOrDefault();
        if (handleMethod is null)
        {
            return [];
        }

        var implementations = await SymbolFinder.FindImplementationsAsync(closedHandlerInterface, solution, cancellationToken: cancellationToken).ConfigureAwait(false);
        var edges = new List<Edge>();
        foreach (var implementation in implementations.OfType<INamedTypeSymbol>())
        {
            var implMethod = implementation.FindImplementationForInterfaceMember(handleMethod) as IMethodSymbol;
            var implMethodId = implMethod is not null ? SymbolIdGenerator.GetId(implMethod.OriginalDefinition) : null;
            if (implMethodId is not null)
            {
                // Multiple handlers for one notification is normal MediatR usage (every subscriber
                // runs), not dispatch ambiguity - certainty stays rta (real implementations found),
                // never downgraded to cha/any just because there's more than one.
                edges.Add(new Edge(callerId, implMethodId, EdgeKind.Calls, null, [], null, ["mediator:publish"], EdgeCertainty.Rta));
            }
        }

        return edges;
    }

    private static string? FindEnclosingMemberId(SyntaxNode node, SemanticModel model)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is Microsoft.CodeAnalysis.CSharp.Syntax.MemberDeclarationSyntax)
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
