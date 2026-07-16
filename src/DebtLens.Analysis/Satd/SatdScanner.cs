using DebtLens.Analysis.SymbolIds;
using DebtLens.Analysis.Walkers;
using DebtLens.Core.Graph;
using CoreLocation = DebtLens.Core.Graph.Location;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DebtLens.Analysis.Satd;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: scans comment trivia for self-admitted-technical-debt markers
/// (skill-independent - not specified by any MVP skill text). Default patterns are the ones the
/// roadmap names explicitly; `--patterns` on the CLI (mvp-cli.md-style option) can replace them
/// entirely, never merge, so a caller who wants the defaults PLUS one more has to repeat them.
/// </summary>
public static class SatdScanner
{
    public static readonly IReadOnlyList<string> DefaultPatterns = ["TODO", "FIXME", "HACK", "XXX", "временно"];

    public static IReadOnlyList<SatdFinding> Scan(
        Compilation compilation, string projectName, string solutionDirectory, IReadOnlyList<string> patterns)
    {
        var findings = new List<SatdFinding>();

        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            var root = tree.GetRoot();

            foreach (var trivia in root.DescendantTrivia())
            {
                if (trivia.Kind() is not (SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia))
                {
                    continue;
                }

                var text = trivia.ToString();
                var matchedPattern = patterns.FirstOrDefault(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
                if (matchedPattern is null)
                {
                    continue;
                }

                var lineSpan = tree.GetLineSpan(trivia.Span);
                var location = new CoreLocation(SymbolWalker.RelativePath(tree.FilePath, solutionDirectory), lineSpan.StartLinePosition.Line + 1);
                var nodeId = FindEnclosingMemberId(trivia.Token, model);

                findings.Add(new SatdFinding(nodeId, projectName, matchedPattern, text.Trim(), location));
            }
        }

        return findings;
    }

    /// <summary>Climbs from the comment's attached token to the nearest type/member declaration with a resolvable symbol - null (file-level) if none (e.g. a using-directive-area or file-header comment).</summary>
    private static string? FindEnclosingMemberId(SyntaxToken token, SemanticModel model)
    {
        for (var node = token.Parent; node is not null; node = node.Parent)
        {
            if (node is Microsoft.CodeAnalysis.CSharp.Syntax.MemberDeclarationSyntax)
            {
                var symbol = model.GetDeclaredSymbol(node);
                var id = symbol is not null ? SymbolIdGenerator.GetId(symbol.OriginalDefinition) : null;
                if (id is not null)
                {
                    return id;
                }
            }
        }

        return null;
    }
}
