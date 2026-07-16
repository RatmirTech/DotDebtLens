namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md train 1.0: `debtlens-mcp` `verify_change_set` - re-checks a changeset.json (produced by `obsolete-cascade`, possibly by an external agent) against the CURRENT report before an agent acts on it.</summary>
public sealed record VerifyChangeSetRequest(string InputPath, string ChangesetPath);
