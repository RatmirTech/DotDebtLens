using DebtLens.Core.Summary;

namespace DebtLens.Workspace;

public sealed record ProjectLoadProgressEvent(string ProjectName, ProjectAnalysisStatus Status, TimeSpan Elapsed);
