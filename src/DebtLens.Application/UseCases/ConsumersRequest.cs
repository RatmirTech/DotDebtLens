namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md train 1.0: `debtlens-mcp` `get_consumers` tool - "who calls/references this node".</summary>
public sealed record ConsumersRequest(string InputPath, string NodeId);
