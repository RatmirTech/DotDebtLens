using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class DeadCodeCommand
{
    public static Command Build(DeadCodeUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var rootsOption = new Option<string>("--roots")
        {
            Description = "auto|entrypoints|public-api",
            DefaultValueFactory = _ => "auto",
        };
        var minConfidenceOption = new Option<string>("--min-confidence")
        {
            Description = "high|medium|low",
            DefaultValueFactory = _ => "high",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|sarif|json",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("dead-code", "Report unreachable code from the CLFG graph.")
        {
            inputOption,
            rootsOption,
            minConfidenceOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new DeadCodeRequest(
                parseResult.GetValue(inputOption)!,
                parseResult.GetValue(rootsOption)!,
                parseResult.GetValue(minConfidenceOption)!);

            var format = parseResult.GetValue(formatOption)!;

            if (format == "sarif")
            {
                var sarif = await useCase.ExecuteSarifAsync(request, cancellationToken).ConfigureAwait(false);
                if (sarif is null)
                {
                    console.MarkupLineInterpolated($"[red]dead-code: no clfg.zip found at '{request.InputPath}'. Run 'debtlens analyze' first.[/]");
                    return (int)ExitCode.AnalysisError;
                }

                // Not console.WriteLine: IAnsiConsole word-wraps at terminal width, which silently
                // corrupts long machine-readable payloads (see FlowCommand/ObsoleteReportCommand).
                Console.Out.WriteLine(sarif);
                return (int)ExitCode.Success;
            }

            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]dead-code: no clfg.zip found at '{request.InputPath}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            switch (format)
            {
                case "json":
                    Console.Out.WriteLine(ToJson(result));
                    break;
                default:
                    RenderTable(console, result);
                    break;
            }

            return (int)ExitCode.Success;
        });

        return command;
    }

    private static void RenderTable(IAnsiConsole console, DeadCodeResult result)
    {
        if (result.DeadCode.Count == 0)
        {
            console.MarkupLine("[green]No dead code found at this confidence level.[/]");
        }
        else
        {
            var table = new Table().Border(TableBorder.Rounded).Title("Dead code");
            table.AddColumn("Symbol");
            table.AddColumn("Kind");
            table.AddColumn("Project");
            table.AddColumn("Confidence");
            table.AddColumn("Location");
            table.AddColumn("KeptBy");

            foreach (var finding in result.DeadCode)
            {
                table.AddRow(
                    finding.Id,
                    finding.Kind,
                    finding.Project ?? "-",
                    finding.Confidence,
                    finding.File is null ? "-" : $"{finding.File}:{finding.Line}",
                    finding.KeptBy.Count == 0 ? "-" : string.Join(", ", finding.KeptBy));
            }

            console.Write(table);
            console.MarkupLineInterpolated($"[grey]{result.DeadCode.Count} dead symbol(s) found.[/]");
        }

        if (result.ReachableOnlyFromTests.Count > 0)
        {
            console.MarkupLineInterpolated($"[yellow]{result.ReachableOnlyFromTests.Count} symbol(s) reachable only from test code:[/]");
            foreach (var finding in result.ReachableOnlyFromTests)
            {
                console.MarkupLineInterpolated($"  {finding.Id}");
            }
        }
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };

    private static string ToJson(DeadCodeResult result) => JsonSerializer.Serialize(result, JsonOutputOptions);
}
