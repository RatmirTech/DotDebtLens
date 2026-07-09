namespace DebtLens.Reachability;

/// <summary>Skill §Reachability: high = private/internal + 0 incoming edges + 0 keep-tags; medium = public in an executable, 0 consumers; low = public in a library, or a keep-tag fired.</summary>
public enum Confidence
{
    High,
    Medium,
    Low,
}
