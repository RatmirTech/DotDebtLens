namespace DebtLens.Workspace;

public enum ExclusionReason
{
    /// <summary>Multi-targeted project; no build matches the requested/highest TFM. DLW003.</summary>
    UnsupportedOrDuplicateTfm,
}

public sealed record ExcludedProjectInfo(string ProjectGroupName, string Detail, ExclusionReason Reason);
