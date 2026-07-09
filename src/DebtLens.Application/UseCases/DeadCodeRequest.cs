namespace DebtLens.Application.UseCases;

public sealed record DeadCodeRequest(string InputPath, string Roots, string MinConfidence);
