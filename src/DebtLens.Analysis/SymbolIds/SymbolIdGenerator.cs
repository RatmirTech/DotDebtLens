using Microsoft.CodeAnalysis;

namespace DebtLens.Analysis.SymbolIds;

/// <summary>
/// Stable node/branch ID rules from skills/debtlens-clfg-format/SKILL.md §4. Never include file
/// paths, line numbers, or content hashes in an ID - only GetDocumentationCommentId() output and
/// the fixed composition rules below, so IDs survive file moves/renames-that-keep-the-symbol-name.
/// </summary>
public static class SymbolIdGenerator
{
    /// <summary>Wraps ISymbol.GetDocumentationCommentId() (T:/M:/P:/F:/N: prefixes). Null for symbols Roslyn can't produce a doc-comment ID for (e.g. some synthesized/error symbols) - callers must fall back to the specific rule for that case (lambda, local function, minimal-API handler, ...).</summary>
    public static string? GetId(ISymbol symbol) => symbol.GetDocumentationCommentId();

    public static string GetProjectId(string projectName) => $"PRJ:{projectName}";

    public static string GetPackageId(string packageId) => $"PKG:{packageId}";

    /// <summary>N is the lambda's ordinal position in its containing method body, by source position - stable while the file is unchanged.</summary>
    public static string GetLambdaId(string containingMethodId, int ordinal) => $"{containingMethodId}#lambda{ordinal}";

    public static string GetLocalFunctionId(string containingMethodId, string localFunctionName) =>
        $"{containingMethodId}#local:{localFunctionName}";

    /// <summary>Minimal-API handler registered via MapGet/MapPost/etc as an inline lambda (no declared method symbol to key off).</summary>
    public static string GetMinimalApiHandlerId(string httpVerb, string route) => $"M:Program#endpoint:{httpVerb}:{route}";

    /// <summary>Top-level statements compile to a synthesized Main with no stable doc-comment ID of its own.</summary>
    public const string TopLevelMainId = "M:Program.<Main>$";

    /// <summary>N is the branch's ordinal position within its method, by source order (skill §4/§6).</summary>
    public static string GetBranchId(string methodId, int ordinal) => $"B:{methodId}#{ordinal}";
}
