namespace DebtLens.Core.Graph;

/// <summary>
/// Only present on `calls` edges from an interface/abstract call to a concrete implementation
/// resolved through DI (skill §5). <see cref="Lifetime"/> is one of Singleton/Scoped/Transient or
/// "Keyed:{key}" - a plain string because of that dynamic suffix, not a closed enum.
/// </summary>
public sealed record ViaDi(
    string Registration,
    Location? Site,
    string Lifetime,
    bool Conditional,
    string? Condition,
    IReadOnlyList<string> Alternatives,
    // CLFG 1.1 (ROADMAP-post-mvp.md 0.2 DI extensions): populated only for a Scrutor `.Decorate<TI,
    // TDecorator>()` edge - the rest of the decoration chain this edge's target wraps, outermost-next
    // first, base implementation last. Null (not just empty) for every non-decorated registration.
    IReadOnlyList<string>? Chain = null);
