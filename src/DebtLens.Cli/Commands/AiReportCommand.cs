using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class AiReportCommand
{
    public static Command Build(AiReportUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var changesetOption = new Option<string>("--changeset")
        {
            Description = "Path to a changeset.json produced by 'obsolete-cascade'.",
            DefaultValueFactory = _ => "./.debtlens/changeset.json",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "md|json",
            DefaultValueFactory = _ => "md",
        };

        var command = new Command("ai-report", "Self-contained context for a proposed changeset: changed symbols, invariants, affected tests, a Jira-ready draft.")
        {
            inputOption,
            changesetOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new AiReportRequest(parseResult.GetValue(inputOption)!, parseResult.GetValue(changesetOption)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]ai-report: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.ChangesetFound)
            {
                console.MarkupLineInterpolated($"[red]ai-report: could not read changeset '{Markup.Escape(request.ChangesetPath)}'. Run 'debtlens obsolete-cascade' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            Console.Out.WriteLine(parseResult.GetValue(formatOption) == "json"
                ? JsonSerializer.Serialize(result, JsonOutputOptions)
                : result.JiraDraft);

            return (int)ExitCode.Success;
        });

        return command;
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
