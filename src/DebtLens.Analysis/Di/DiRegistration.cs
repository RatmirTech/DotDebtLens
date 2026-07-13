using CoreLocation = DebtLens.Core.Graph.Location;

namespace DebtLens.Analysis.Di;

/// <summary>One resolved `Add{Scoped,Singleton,Transient}&lt;TI,TImpl&gt;()`-style registration, keyed by interface method ID in <see cref="DiRegistrationTable"/>.</summary>
public sealed record DiRegistration(
    string ImplementationMethodId,
    string Registration,
    CoreLocation? Site,
    string Lifetime,
    bool Conditional,
    string? Condition,
    // ROADMAP-post-mvp.md 0.2 DI extensions: Scrutor `.Decorate<TI,TDecorator>()` replaces TI's
    // registration with the decorator, recording what it wraps here (outermost decorator first, base
    // implementation last) - InterfaceDispatchLinker copies this straight into ViaDi.Chain.
    IReadOnlyList<string>? Chain = null)
{
    public IReadOnlyList<string> Chain { get; init; } = Chain ?? [];
}
