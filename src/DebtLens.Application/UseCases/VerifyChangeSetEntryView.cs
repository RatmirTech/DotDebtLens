namespace DebtLens.Application.UseCases;

/// <summary><see cref="StillExists"/> false means the node is gone from the current report (renamed/deleted/re-analyzed) - the changeset entry drifted and an agent must not act on it blindly.</summary>
public sealed record VerifyChangeSetEntryView(string NodeId, bool StillExists, bool CurrentlyObsolete);
