namespace DebtLens.Core.Graph;

/// <summary>Closed kind list for CLFG 1.1 dispatch-edge certainty (ROADMAP-post-mvp.md 0.2 item 3).</summary>
public static class EdgeCertainty
{
    /// <summary>A direct, statically-bound call/construction - not a virtual dispatch at all.</summary>
    public const string Exact = "exact";

    /// <summary>Interface/abstract call resolved to a single implementation via a matched DI registration.</summary>
    public const string DiResolved = "di-resolved";

    /// <summary>No DI registration; resolved via class-hierarchy analysis, narrowed to implementations whose type is instantiated somewhere in the solution (reachable-type analysis).</summary>
    public const string Rta = "rta";

    /// <summary>No DI registration, no RTA evidence of instantiation - the implementation exists in the class hierarchy but nothing observed constructs it.</summary>
    public const string Cha = "cha";

    /// <summary>Fully unconstrained resolution (e.g. service-locator GetService&lt;T&gt; with no matching DI registration) - the least trustworthy grade.</summary>
    public const string Any = "any";

    public static readonly IReadOnlyList<string> KnownValues = [Exact, DiResolved, Rta, Cha, Any];
}
