using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class SatdCommand
{
    public static Command Build(SatdUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|json",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("satd", "Self-admitted technical debt comments (TODO/FIXME/HACK/...).")
        {
            inputOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new SatdRequest(parseResult.GetValue(inputOption)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]satd: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (parseResult.GetValue(formatOption) == "json")
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(result, JsonOutputOptions));
                return (int)ExitCode.Success;
            }

            if (result.Findings.Count == 0)
            {
                console.MarkupLine("[green]No SATD comments found.[/]");
                return (int)ExitCode.Success;
            }

            var table = new Table().Border(TableBorder.Rounded).Title("SATD");
            table.AddColumn("Pattern");
            table.AddColumn("Node");
            table.AddColumn("Location");
            table.AddColumn("Text");
            foreach (var finding in result.Findings.OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Line))
            {
                table.AddRow(finding.Pattern, Markup.Escape(finding.NodeId ?? "-"), Markup.Escape($"{finding.File}:{finding.Line}"), Markup.Escape(finding.Text));
            }

            console.Write(table);
            console.MarkupLineInterpolated($"[grey]{result.Findings.Count} SATD comment(s) found.[/]");
            return (int)ExitCode.Success;
        });

        return command;
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
