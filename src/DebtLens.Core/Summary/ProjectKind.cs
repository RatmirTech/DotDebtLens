namespace DebtLens.Core.Summary;

/// <summary>Used by Reachability (stage 5) to pick default BFS roots: entrypoints + public API of libraries.</summary>
public enum ProjectKind
{
    Executable,
    Library,
    Test,
}
