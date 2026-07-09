namespace DebtLens.Core.Graph;

/// <summary>Closed kind list for CLFG v1 branch points (skill §6).</summary>
public static class BranchKind
{
    public const string If = "if";
    public const string Switch = "switch";
    public const string Ternary = "ternary";
    public const string Pattern = "pattern";
    public const string Try = "try";

    public static readonly IReadOnlyList<string> KnownValues = [If, Switch, Ternary, Pattern, Try];
}
