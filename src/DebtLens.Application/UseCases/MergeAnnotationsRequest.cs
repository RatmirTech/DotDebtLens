namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.4: `merge-annotations`. AnnotationsFilePath is a JSON array of {nodeId, label, note, author?} - the shape a UI's "mark as stale-candidate" export would produce.</summary>
public sealed record MergeAnnotationsRequest(string InputPath, string AnnotationsFilePath, string? OutputPath);

public sealed record AnnotationRecord(string NodeId, string Label, string Note, string? Author);
