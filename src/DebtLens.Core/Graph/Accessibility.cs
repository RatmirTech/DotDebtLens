namespace DebtLens.Core.Graph;

/// <summary>
/// CLFG v1 closed 4-value set (skill §3). C# has more combinations (protected internal, private
/// protected); the mapping from ISymbol.DeclaredAccessibility to these 4 values is a stage-3 walker
/// decision, not a Core concern.
/// </summary>
public enum Accessibility
{
    Public,
    Internal,
    Protected,
    Private,
}
