namespace DebtLens.Application.Estimation;

/// <summary>
/// ROADMAP-post-mvp.md 0.5: a declarative set of homogeneous work-unit categories (`.debtlens/
/// profiles/*.json` - JSON, not the roadmap's `*.yml`, for the same reason as 0.3's policy.json: no
/// YAML library is a dependency anywhere in this solution). Money is never a unit here - only hours
/// and capacity (skill-independent product requirement carried over from the roadmap's own header).
/// </summary>
public sealed record WorkCategory(string Name, string Description);

public sealed record WorkProfile(string Name, IReadOnlyList<WorkCategory> Categories);

/// <summary>Built-in profiles shipped with the tool - a user's own `.debtlens/profiles/*.json` is just another WorkProfile on disk, these are simply pre-populated ones `estimate --profile <name>` recognizes without a file.</summary>
public static class BuiltInWorkProfiles
{
    /// <summary>Matches what obsolete-cascade's changeset.json actually contains - one entry per symbol proposed for [Obsolete], no finer classification attempted.</summary>
    public static readonly WorkProfile Default = new(
        "default",
        [new WorkCategory("delete-symbol", "Remove or deprecate one graph symbol (type/method/property/field).")]);

    /// <summary>
    /// ROADMAP-post-mvp.md 0.5 item 5 (document-to-relational, Mongo -> Postgres). Categories only -
    /// this build does NOT compute n_c for these automatically (no MongoDB-schema scanner is
    /// implemented); a caller supplies counts manually via a plain {"category": count} file passed to
    /// `estimate --scope`. See docs/limitations.md.
    /// </summary>
    public static readonly WorkProfile DocumentToRelational = new(
        "document-to-relational",
        [
            new WorkCategory("normalize-nested-doc", "Flatten one embedded/nested document shape into its own relational table."),
            new WorkCategory("rewrite-aggregation-stage", "Rewrite one MongoDB aggregation pipeline stage as SQL."),
            new WorkCategory("update-registration", "Update one DI registration/connection-string/migration wiring point."),
            new WorkCategory("delete-symbol", "Remove one Mongo-specific type/method no longer needed after the move."),
        ]);

    public static WorkProfile? FindByName(string name) => name switch
    {
        "default" => Default,
        "document-to-relational" => DocumentToRelational,
        _ => null,
    };
}
