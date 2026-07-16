namespace DebtLens.Core.Graph;

/// <summary>
/// CLFG 1.3 (ROADMAP-post-mvp.md train 0.4, feature-flags.json): one feature flag detected in code
/// (a call gated by `IFeatureManager.IsEnabledAsync("Name")` or `IConfiguration["Features:Name"]`),
/// cross-referenced against every `appsettings*.json` file found in the solution.
/// <see cref="Verdict"/> is one of <see cref="FeatureFlagVerdict"/>'s constants - deliberately not the
/// full dead-by-flag/stale vocabulary from the roadmap: those need usage/time evidence (see
/// docs/limitations.md), this build only derives what's honestly knowable from code + config alone.
/// </summary>
public sealed record FeatureFlag(
    string Name,
    string Verdict,
    IReadOnlyList<string> ConsumedBy,
    IReadOnlyDictionary<string, bool> EnvironmentValues,
    IReadOnlyList<string> GateNodeIds);

public static class FeatureFlagVerdict
{
    /// <summary>No appsettings file mentions this flag at all - code checks a key nothing ever defines.</summary>
    public const string Undefined = "undefined";

    /// <summary>Every environment that defines it agrees on the same true/false value - a candidate for deleting the flag and inlining that value.</summary>
    public const string Constant = "constant";

    /// <summary>At least two environments disagree - the flag is doing real work.</summary>
    public const string ActiveToggle = "active-toggle";

    public static readonly IReadOnlyList<string> KnownValues = [Undefined, Constant, ActiveToggle];
}

public static class FeatureFlagConsumer
{
    public const string CodeGate = "code-gate";
    public const string ConfigOnly = "config-only";
}
