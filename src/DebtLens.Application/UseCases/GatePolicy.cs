namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: `.debtlens/policy.json` (roadmap names it `policy.yml` - this build uses
/// JSON instead: no YAML library is already a dependency anywhere in the solution, and the roadmap's
/// own "Policy-схема публикуется как JSON Schema" line means JSON is already the canonical shape
/// either way. See docs/limitations.md).
/// </summary>
public sealed record GatePolicy(
    int? MaxDeadCodeHigh = null,
    int? MaxDeadCodeMedium = null,
    int? MaxCycles = null,
    int? MaxSatd = null,
    IReadOnlyList<string>? BannedPackages = null,
    bool Ratchet = false);

/// <summary>The metrics a policy is evaluated against - also what gets written as a ratchet baseline.</summary>
public sealed record GateMetrics(int DeadCodeHigh, int DeadCodeMedium, int Cycles, int Satd, IReadOnlyList<string> BannedPackagesInUse);

public sealed record GateCheck(string Name, bool Passed, string Detail);

public sealed record GateResult(bool PolicyFound, bool Passed, GateMetrics Metrics, IReadOnlyList<GateCheck> Checks, bool BaselineWritten);
