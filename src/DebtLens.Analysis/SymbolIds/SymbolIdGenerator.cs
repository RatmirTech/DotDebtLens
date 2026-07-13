using Microsoft.CodeAnalysis;

namespace DebtLens.Analysis.SymbolIds;

/// <summary>
/// Stable node/branch ID rules from skills/debtlens-clfg-format/SKILL.md §4. Never include file
/// paths, line numbers, or content hashes in an ID - only GetDocumentationCommentId() output and
/// the fixed composition rules below, so IDs survive file moves/renames-that-keep-the-symbol-name.
///
/// CLFG 2.0 (ROADMAP-post-mvp.md train 1.0, format 2.0): every symbol-derived ID is now
/// assembly-qualified (<c>{Assembly}!{DocCommentId}</c>), closing the doc-comment-ID collision that
/// 1.1's <c>Node.Assembly</c> field could only flag (DLW011), not prevent - two same-named types in
/// different projects, or the synthesized top-level <c>Main</c> across multiple entrypoint projects,
/// now produce distinct IDs because their containing assemblies differ. Pre-2.0 reports must be
/// migrated with `debtlens convert` (docs/clfg-schema/CHANGELOG.md) - this is a breaking ID-shape
/// change, not an additive one.
/// </summary>
public static class SymbolIdGenerator
{
    /// <summary>Wraps ISymbol.GetDocumentationCommentId() (T:/M:/P:/F:/N: prefixes), prefixed with the containing assembly name. Null for symbols Roslyn can't produce a doc-comment ID for (e.g. some synthesized/error symbols) - callers must fall back to the specific rule for that case (lambda, local function, minimal-API handler, ...).</summary>
    public static string? GetId(ISymbol symbol)
    {
        var docId = symbol.GetDocumentationCommentId();
        if (docId is null)
        {
            return null;
        }

        var assembly = symbol.ContainingAssembly?.Name;
        return assembly is null ? docId : $"{assembly}!{docId}";
    }

    public static string GetProjectId(string projectName) => $"PRJ:{projectName}";

    public static string GetPackageId(string packageId) => $"PKG:{packageId}";

    /// <summary>N is the lambda's ordinal position in its containing method body, by source position - stable while the file is unchanged.</summary>
    public static string GetLambdaId(string containingMethodId, int ordinal) => $"{containingMethodId}#lambda{ordinal}";

    public static string GetLocalFunctionId(string containingMethodId, string localFunctionName) =>
        $"{containingMethodId}#local:{localFunctionName}";

    /// <summary>Minimal-API handler registered via MapGet/MapPost/etc as an inline lambda (no declared method symbol to key off). Assembly-qualified like every other node ID (format 2.0) since the same route pattern can occur in more than one project.</summary>
    public static string GetMinimalApiHandlerId(string assemblyName, string httpVerb, string route) =>
        $"{assemblyName}!M:Program#endpoint:{httpVerb}:{route}";

    /// <summary>N is the branch's ordinal position within its method, by source order (skill §4/§6).</summary>
    public static string GetBranchId(string methodId, int ordinal) => $"B:{methodId}#{ordinal}";

    /// <summary>Strips the `{Assembly}!` prefix a format-2.0 ID carries, recovering the bare Roslyn doc-comment ID. Needed only when handing an ID back to a Roslyn API that expects that bare shape (e.g. <c>DocumentationCommentId.GetFirstSymbolForDeclarationId</c>) - never for anything stored in or compared against the CLFG graph itself.</summary>
    public static string StripAssemblyPrefix(string id)
    {
        var bang = id.IndexOf('!');
        return bang < 0 ? id : id[(bang + 1)..];
    }
}
