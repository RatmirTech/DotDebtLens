namespace DebtLens.Application.UseCases;

public sealed record ObsoleteCascadeResult(bool InputFound, bool RootFound, Changeset? Changeset);
