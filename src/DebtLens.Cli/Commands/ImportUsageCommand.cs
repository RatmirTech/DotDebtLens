using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class ImportUsageCommand
{
    public static Command Build(ImportUsageUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var usageArgument = new Argument<string>("usage-file")
        {
            Description = "JSON array of {route, rps, windowDays, observedAt?, source?} (an RPS export - no live Grafana/Prometheus connector in this build).",
        };
        var outputOption = new Option<string?>("--output")
        {
            Description = "Write the enriched report here instead of overwriting the input clfg.zip in place.",
        };

        var command = new Command("import-usage", "Match an RPS export to HTTP entrypoints by route and attach runtime evidence.")
        {
            inputOption,
            usageArgument,
            outputOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new ImportUsageRequest(parseResult.GetValue(inputOption)!, parseResult.GetValue(usageArgument)!, parseResult.GetValue(outputOption));
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]import-usage: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.UsageFileFound)
            {
                console.MarkupLineInterpolated($"[red]import-usage: usage file not found: '{Markup.Escape(request.UsageFilePath)}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            console.MarkupLineInterpolated($"[green]import-usage: matched {result.MatchedCount} route(s), wrote {Markup.Escape(result.WrittenPath!)}.[/]");
            if (result.UnmatchedRoutes.Count > 0)
            {
                console.MarkupLineInterpolated($"[yellow]{result.UnmatchedRoutes.Count} route(s) in the usage file matched no HTTP entrypoint: {Markup.Escape(string.Join(", ", result.UnmatchedRoutes))}[/]");
            }

            return (int)ExitCode.Success;
        });

        return command;
    }
}
