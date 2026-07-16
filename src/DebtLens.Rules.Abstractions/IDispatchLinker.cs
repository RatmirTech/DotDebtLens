using DebtLens.Core.Graph;
using Microsoft.CodeAnalysis;

namespace DebtLens.Rules.Abstractions;

/// <summary>
/// ROADMAP-post-mvp.md train 1.0 SDK: extension point for a custom dispatch linker - the same shape
/// `InterfaceDispatchLinker` and `MediatRLinker` already use internally (a linker needs live
/// Roslyn <see cref="Solution"/>/<see cref="Compilation"/> access, not just the primitive graph, to
/// resolve a framework-specific dispatch pattern via <c>SymbolFinder</c>/semantic-model queries).
/// `MediatRLinker` is the reference implementation: it was hardcoded into `AnalyzeUseCase` before this
/// train, and is now just the first entry in the linker list `AnalyzeUseCase` iterates - see its
/// constructor. No assembly-scanning/plugin-discovery mechanism exists here.
/// </summary>
public interface IDispatchLinker
{
    Task<IReadOnlyList<Edge>> LinkAsync(
        Solution solution,
        IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects,
        CancellationToken cancellationToken);
}
