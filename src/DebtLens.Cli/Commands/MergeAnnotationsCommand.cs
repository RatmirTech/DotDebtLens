using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class MergeAnnotationsCommand
{
    public static Command Build(MergeAnnotationsUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var annotationsArgument = new Argument<string>("annotations-file")
        {
            Description = "JSON array of {nodeId, label, note, author?} - e.g. a UI's \"mark as stale-candidate\" export.",
        };
        var outputOption = new Option<string?>("--output")
        {
            Description = "Write the enriched report here instead of overwriting the input clfg.zip in place.",
        };

        var command = new Command("merge-annotations", "Merge manual annotations (labels/notes) into a report as manual evidence.")
        {
            inputOption,
            annotationsArgument,
            outputOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new MergeAnnotationsRequest(parseResult.GetValue(inputOption)!, parseResult.GetValue(annotationsArgument)!, parseResult.GetValue(outputOption));
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]merge-annotations: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.AnnotationsFileFound)
            {
                console.MarkupLineInterpolated($"[red]merge-annotations: annotations file not found: '{Markup.Escape(request.AnnotationsFilePath)}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            console.MarkupLineInterpolated($"[green]merge-annotations: merged {result.MergedCount} annotation(s), wrote {Markup.Escape(result.WrittenPath!)}.[/]");
            if (result.UnknownNodeIds.Count > 0)
            {
                console.MarkupLineInterpolated($"[yellow]{result.UnknownNodeIds.Count} node id(s) in the annotations file don't exist in this report: {Markup.Escape(string.Join(", ", result.UnknownNodeIds))}[/]");
            }

            return (int)ExitCode.Success;
        });

        return command;
    }
}
