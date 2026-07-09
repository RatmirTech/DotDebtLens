using System.CommandLine;
using System.Text;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class FlowCommand
{
    public static Command Build(FlowUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var entryOption = new Option<string>("--entry")
        {
            Description = "Entry point: symbol name, doc-comment ID, or route (\"GET /api/orders/{id}\").",
            Required = true,
        };
        var depthOption = new Option<int>("--depth")
        {
            Description = "0 = to the leaves.",
            DefaultValueFactory = _ => 0,
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "mermaid|json|clfg",
            DefaultValueFactory = _ => "mermaid",
        };

        var command = new Command("flow", "Export one execution chain from a given entry point.")
        {
            inputOption,
            entryOption,
            depthOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new FlowRequest(
                parseResult.GetValue(inputOption)!,
                parseResult.GetValue(entryOption)!,
                parseResult.GetValue(depthOption));

            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            switch (result.Status)
            {
                case FlowStatus.InputNotFound:
                    console.MarkupLineInterpolated($"[red]flow: no clfg.zip found at '{request.InputPath}'. Run 'debtlens analyze' first.[/]");
                    return (int)ExitCode.AnalysisError;
                case FlowStatus.EntryNotFound:
                    console.MarkupLineInterpolated($"[red]flow: no node matches entry '{request.Entry}'.[/]");
                    return (int)ExitCode.AnalysisError;
                case FlowStatus.EntryAmbiguous:
                    console.MarkupLineInterpolated($"[red]flow: entry '{request.Entry}' matches {result.AmbiguousCandidates.Count} nodes - be more specific:[/]");
                    foreach (var candidate in result.AmbiguousCandidates)
                    {
                        console.MarkupLineInterpolated($"  {candidate}");
                    }

                    return (int)ExitCode.AnalysisError;
            }

            var format = parseResult.GetValue(formatOption)!;

            // Deliberately not console.WriteLine here: IAnsiConsole word-wraps at the terminal
            // width, which silently corrupts machine-readable payloads (a long JSON/mermaid line
            // gets a real newline inserted mid-token). Writing straight to Console.Out is safe -
            // this is Cli's own presentation layer, "no Console.* outside Cli" doesn't apply here.
            Console.Out.WriteLine(format switch
            {
                "json" => ToJson(result),
                "clfg" => ToClfgFragmentJson(result),
                _ => ToMermaid(result),
            });

            return (int)ExitCode.Success;
        });

        return command;
    }

    private static string ToMermaid(FlowResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine("graph TD");

        var aliasOf = result.Nodes
            .Select((n, i) => (n.Id, Alias: $"n{i}"))
            .ToDictionary(x => x.Id, x => x.Alias, StringComparer.Ordinal);

        foreach (var node in result.Nodes)
        {
            // node.Name alone ("Get") is ambiguous the moment two types share a method name - which
            // is common (every interface/impl pair in an AC-1-style chain does). ShortLabel keeps
            // the diagram readable without the full doc-comment ID's noise (parameter types, prefix).
            var label = EscapeMermaidLabel(ShortLabel(node.Id));
            var shape = node.IsEntry ? $"{aliasOf[node.Id]}([\"{label}\"])" : $"{aliasOf[node.Id]}[\"{label}\"]";
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"    {shape}");
        }

        foreach (var edge in result.Edges)
        {
            if (!aliasOf.TryGetValue(edge.From, out var from) || !aliasOf.TryGetValue(edge.To, out var to))
            {
                continue;
            }

            var labelParts = new List<string> { edge.Kind };
            if (edge.ConditionOutcomes.Count > 0)
            {
                labelParts.Add(string.Join(",", edge.ConditionOutcomes));
            }

            if (edge.ViaDiRegistration is not null)
            {
                labelParts.Add(edge.ViaDiConditional ? "DI,conditional" : "DI");
            }

            if (edge.Tags.Count > 0)
            {
                labelParts.AddRange(edge.Tags);
            }

            var arrow = edge.ViaDiRegistration is not null ? "-.->" : "-->";
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"    {from} {arrow}|\"{EscapeMermaidLabel(string.Join(" ", labelParts))}\"| {to}");
        }

        return sb.ToString();
    }

    private static string EscapeMermaidLabel(string text) => text.Replace("\"", "'", StringComparison.Ordinal);

    /// <summary>"M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)" -> "OrdersController.GetById" - drops the doc-id prefix, namespace, and parameter list.</summary>
    private static string ShortLabel(string nodeId)
    {
        var withoutPrefix = nodeId.Length > 2 && nodeId[1] == ':' ? nodeId[2..] : nodeId;
        var parenIndex = withoutPrefix.IndexOf('(', StringComparison.Ordinal);
        var withoutParams = parenIndex >= 0 ? withoutPrefix[..parenIndex] : withoutPrefix;
        var lastDot = withoutParams.LastIndexOf('.');
        if (lastDot < 0)
        {
            return withoutParams;
        }

        var container = withoutParams[..lastDot];
        var memberName = withoutParams[(lastDot + 1)..];
        var secondLastDot = container.LastIndexOf('.');
        var typeName = secondLastDot < 0 ? container : container[(secondLastDot + 1)..];
        return $"{typeName}.{memberName}";
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };

    private static string ToJson(FlowResult result) => JsonSerializer.Serialize(new { result.ResolvedEntryId, result.Nodes, result.Edges }, JsonOutputOptions);

    /// <summary>
    /// A JSON fragment mirroring CLFG's own node/edge field shape (id/kind/name/from/to/...), not a
    /// full clfg.zip container - flow exports a subgraph for quick inspection, not a re-importable
    /// report. This scope decision isn't spelled out by any skill text; see docs/limitations.md.
    /// </summary>
    private static string ToClfgFragmentJson(FlowResult result) => JsonSerializer.Serialize(
        new
        {
            nodes = result.Nodes.Select(n => new { id = n.Id, kind = n.Kind, name = n.Name }),
            edges = result.Edges.Select(e => new
            {
                from = e.From,
                to = e.To,
                kind = e.Kind,
                conditions = e.ConditionOutcomes,
                viaDi = e.ViaDiRegistration is null ? null : new { registration = e.ViaDiRegistration, conditional = e.ViaDiConditional },
                tags = e.Tags,
            }),
        },
        JsonOutputOptions);
}
