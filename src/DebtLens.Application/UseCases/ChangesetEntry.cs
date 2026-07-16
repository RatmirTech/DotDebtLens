namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: one proposed `[Obsolete(reason)]` addition. changeset.json is a plain
/// (non-CLFG) report artifact - `apply` is --dry-run-only in this build (no DocumentEditor write path
/// exists yet - see docs/limitations.md), so this only ever describes what WOULD change, never a
/// Roslyn edit script.
/// </summary>
public sealed record ChangesetEntry(string NodeId, string Kind, string? File, int? Line, bool AlreadyObsolete);

public sealed record Changeset(string Root, string Reason, DateTimeOffset GeneratedAt, IReadOnlyList<ChangesetEntry> Entries);
