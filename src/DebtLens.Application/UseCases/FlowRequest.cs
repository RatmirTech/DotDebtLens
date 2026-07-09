namespace DebtLens.Application.UseCases;

/// <summary>Entry: doc-comment ID, symbol/name substring, or "VERB route" (route resolution activates once EntrypointDetector tags nodes, plan stage 5). Depth 0 = to the leaves.</summary>
public sealed record FlowRequest(string InputPath, string Entry, int Depth);
