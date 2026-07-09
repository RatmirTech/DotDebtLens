namespace DebtLens.Core.Graph;

public sealed record ObsoleteInfo(bool IsObsolete, string? Message = null, bool? IsError = null)
{
    public static readonly ObsoleteInfo NotObsolete = new(false);
}
