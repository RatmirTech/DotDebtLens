namespace DebtLens.Core.Summary;

public enum ProjectAnalysisStatus
{
    /// <summary>Compiled without Error-severity diagnostics; included in the graph.</summary>
    Loaded,

    /// <summary>Has Error-severity compilation diagnostics; excluded from the graph, drives exit code 3.</summary>
    Degraded,

    /// <summary>Multi-targeted project with no build matching the requested/highest TFM (DLW003).</summary>
    ExcludedUnsupportedTfm,
}
