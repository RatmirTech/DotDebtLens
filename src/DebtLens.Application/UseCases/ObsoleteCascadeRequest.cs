namespace DebtLens.Application.UseCases;

public sealed record ObsoleteCascadeRequest(string InputPath, string RootId, string Reason, string ChangesetOutputPath);
