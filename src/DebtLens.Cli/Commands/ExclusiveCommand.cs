using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class ExclusiveCommand
{
    public static Command Build(ExclusiveUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var rootsOption = new Option<string>("--roots")
        {
            Description = "Comma-separated entrypoint node ids (see entrypoints.json) to evaluate, e.g. \"M:Shop.Api.OrdersController.Delete(System.Guid)\".",
            Required = true,
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|json",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("exclusive", "What's reachable ONLY from the given entrypoints - what removing them alone would free up.")
        {
            inputOption,
            rootsOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var roots = parseResult.GetValue(rootsOption)!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var request = new ExclusiveRequest(parseResult.GetValue(inputOption)!, roots);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]exclusive: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (result.UnresolvedRoots.Count > 0)
            {
                // Node ids can legitimately contain '[' ']' (array-typed parameters in a doc-comment
                // id, e.g. "System.String[]") - Markup.Escape guards every dynamic value rendered
                // through Spectre below, not just this one, against being misparsed as a style tag.
                console.MarkupLineInterpolated($"[yellow]exclusive: {result.UnresolvedRoots.Count} --roots value(s) don't match any entrypoint and were ignored: {Markup.Escape(string.Join(", ", result.UnresolvedRoots))}[/]");
            }

            if (result.SelectedRoots.Count == 0)
            {
                console.MarkupLine("[red]exclusive: none of --roots matched a known entrypoint.[/]");
                return (int)ExitCode.AnalysisError;
            }

            var format = parseResult.GetValue(formatOption)!;
            if (format == "json")
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(result, JsonOutputOptions));
                return (int)ExitCode.Success;
            }

            if (result.ExclusiveNodes.Count == 0)
            {
                console.MarkupLine("[green]Nothing is exclusively reachable from these roots - every reachable node is also kept alive elsewhere.[/]");
                return (int)ExitCode.Success;
            }

            var table = new Table().Border(TableBorder.Rounded).Title("Exclusively reachable");
            table.AddColumn("Node");
            table.AddColumn("Kind");
            table.AddColumn("Project");
            table.AddColumn("Location");
            foreach (var node in result.ExclusiveNodes)
            {
                table.AddRow(Markup.Escape(node.Id), node.Kind, Markup.Escape(node.Project ?? "-"), node.File is null ? "-" : Markup.Escape($"{node.File}:{node.Line}"));
            }

            console.Write(table);
            var selectedRoots = Markup.Escape(string.Join(", ", result.SelectedRoots));
            console.MarkupLineInterpolated($"[grey]{result.ExclusiveNodes.Count} node(s) would become unreachable if only [[{selectedRoots}]] were removed.[/]");
            return (int)ExitCode.Success;
        });

        return command;
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
