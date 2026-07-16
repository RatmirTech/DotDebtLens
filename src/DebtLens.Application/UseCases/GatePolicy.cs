namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: `.debtlens/policy.json` (roadmap names it `policy.yml` - this build uses
/// JSON instead: no YAML library is already a dependency anywhere in the solution, and the roadmap's
/// own "Policy-схема публикуется как JSON Schema" line means JSON is already the canonical shape
/// either way. See docs/limitations.md).
///
/// Train 1.0: <see cref="BannedPackages"/> upgraded from a bare package-ID list (0.3) to a managed
/// rule list carrying a reason and an optional grace period - a breaking change to policy.json's own
/// shape (not CLFG's; policy.json was never part of the CLFG schema/version contract). A package still
/// in use past its grace period fails the gate; one still within grace is reported (and surfaced in
/// `--sarif` output as DL0008, Note severity) but does not fail the run.
/// </summary>
public sealed record GatePolicy(
    int? MaxDeadCodeHigh = null,
    int? MaxDeadCodeMedium = null,
    int? MaxCycles = null,
    int? MaxSatd = null,
    IReadOnlyList<BannedPackageRule>? BannedPackages = null,
    bool Ratchet = false);

/// <summary>A banned package: <see cref="GraceUntil"/> null or already past means any use blocks the gate; a future date means it's reported but does not fail the run until that date passes.</summary>
public sealed record BannedPackageRule(string Id, string? Reason = null, DateTimeOffset? GraceUntil = null);

/// <summary>The metrics a policy is evaluated against - also what gets written as a ratchet baseline.</summary>
public sealed record GateMetrics(
    int DeadCodeHigh,
    int DeadCodeMedium,
    int Cycles,
    int Satd,
    IReadOnlyList<string> BannedPackagesInUse,
    IReadOnlyList<string>? BannedPackagesBlocking = null)
{
    public IReadOnlyList<string> BannedPackagesBlocking { get; init; } = BannedPackagesBlocking ?? [];
}

public sealed record GateCheck(string Name, bool Passed, string Detail);

public sealed record GateResult(bool PolicyFound, bool Passed, GateMetrics Metrics, IReadOnlyList<GateCheck> Checks, bool BaselineWritten);
