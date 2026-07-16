namespace DebtLens.Application.UseCases;

public sealed record ApplyResult(bool ChangesetFound, Changeset? Changeset);
