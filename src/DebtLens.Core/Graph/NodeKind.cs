namespace DebtLens.Core.Graph;

/// <summary>
/// Closed kind list for CLFG v1 nodes (skill §3). Modeled as string constants, not an enum:
/// readers must accept unknown kinds and render them generically (skill §8), which a plain string
/// supports for free. "branch-stub" is reserved and must never be used - branches live in branches.json.
/// </summary>
public static class NodeKind
{
    public const string Project = "project";
    public const string Namespace = "namespace";
    public const string Type = "type";
    public const string Method = "method";
    public const string Property = "property";
    public const string Field = "field";
    public const string Endpoint = "endpoint";
    public const string Package = "package";

    public static readonly IReadOnlyList<string> KnownValues =
        [Project, Namespace, Type, Method, Property, Field, Endpoint, Package];
}
