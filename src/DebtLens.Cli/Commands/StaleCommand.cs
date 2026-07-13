using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class StaleCommand
{
    public static Command Build(StaleUseCase useCase, IAnsiConsole console)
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

        var command = new Command("stale", "DL0006 StaleEndpoint: HTTP entrypoints that are statically isolated, have zero recent traffic, and were manually confirmed stale.")
        {
            inputOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new StaleRequest(parseResult.GetValue(inputOption)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]stale: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (parseResult.GetValue(formatOption) == "json")
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(result, JsonOutputOptions));
                return (int)ExitCode.Success;
            }

            if (result.Endpoints.Count == 0)
            {
                console.MarkupLine("[green]No endpoint meets all three staleness conditions (static isolation + zero traffic + manual confirmation).[/]");
                return (int)ExitCode.Success;
            }

            var table = new Table().Border(TableBorder.Rounded).Title("Stale endpoints");
            table.AddColumn("Node");
            table.AddColumn("Route");
            table.AddColumn("Reasons");
            foreach (var endpoint in result.Endpoints)
            {
                table.AddRow(Markup.Escape(endpoint.NodeId), Markup.Escape(endpoint.Route ?? "-"), Markup.Escape(string.Join("; ", endpoint.Reasons)));
            }

            console.Write(table);
            return (int)ExitCode.Success;
        });

        return command;
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
