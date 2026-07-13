namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.5: `estimate --profile --scope`. Profile is a built-in name ("default"/"document-to-relational") or a path to a WorkProfile JSON file; Scope is a changeset.json (obsolete-cascade output - every entry counts as one "delete-symbol" unit) or a plain {"category": count} JSON file.</summary>
public sealed record EstimateRequest(
    string ProfileName,
    string ScopePath,
    string RatesPath,
    int Samples,
    double? CapacityPeople,
    double? CapacityHoursPerPersonPerWeek,
    int? Seed);
