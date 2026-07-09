namespace DebtLens.Core.Graph;

/// <summary>Closed kind list for CLFG v1 edges (skill §5).</summary>
public static class EdgeKind
{
    public const string Calls = "calls";
    public const string Reads = "reads";
    public const string Writes = "writes";
    public const string References = "references";
    public const string Implements = "implements";
    public const string Inherits = "inherits";
    public const string Overrides = "overrides";
    public const string Injects = "injects";
    public const string Registers = "registers";
    public const string Tests = "tests";
    public const string UsesPackage = "usesPackage";

    /// <summary>Reserved for v1: symbol -> configKey. Not produced by the MVP pipeline yet.</summary>
    public const string Configures = "configures";

    public static readonly IReadOnlyList<string> KnownValues =
        [Calls, Reads, Writes, References, Implements, Inherits, Overrides, Injects, Registers, Tests, UsesPackage, Configures];
}
