namespace DebtLens.Core.Graph;

/// <summary>Closed kind list for CLFG v1 entrypoints (skill §7).</summary>
public static class EntrypointKind
{
    public const string Http = "http";
    public const string Main = "main";
    public const string Hosted = "hosted";
    public const string Test = "test";
    public const string PublicApi = "public-api";

    public static readonly IReadOnlyList<string> KnownValues = [Http, Main, Hosted, Test, PublicApi];
}
