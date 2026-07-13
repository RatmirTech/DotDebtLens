namespace DebtLens.Application.UseCases;

/// <summary>
/// <see cref="UnresolvedReferenceCount"/>: an edge/branch/component reference whose base symbol never
/// got its own Node in the OLD report (typically a metadata-only/framework target - see
/// docs/limitations.md's `debtlens convert` entry) carries no Assembly to qualify it with. Left as its
/// bare 1.x ID rather than guessed - re-running `analyze` on the original source is the only way to
/// close this gap; `convert` is a best-effort migration for when the source isn't available anymore.
/// </summary>
public sealed record ConvertResult(
    bool InputFound,
    bool AlreadyCurrentVersion,
    string OldSchemaVersion,
    string NewSchemaVersion,
    int NodeCount,
    int UnresolvedReferenceCount);
