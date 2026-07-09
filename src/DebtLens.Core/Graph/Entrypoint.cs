namespace DebtLens.Core.Graph;

/// <summary>CLFG v1 entrypoint (skill §7). <see cref="Kind"/> is one of <see cref="EntrypointKind"/>'s constants.</summary>
public sealed record Entrypoint(string Node, string Kind, string? Route);
