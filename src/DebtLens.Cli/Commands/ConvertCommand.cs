using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class ConvertCommand
{
    public static Command Build(ConvertUseCase useCase, IAnsiConsole console)
    {
        var oldArgument = new Argument<string>("old")
        {
            Description = "Pre-2.0 CLFG report directory or clfg.zip file to migrate.",
        };
        var newArgument = new Argument<string>("new")
        {
            Description = "Destination clfg.zip path (or directory) for the migrated 2.0 report.",
        };

        var command = new Command("convert", "Migrate a pre-2.0 clfg.zip to the 2.0 assembly-qualified ID format ({Assembly}!{DocCommentId}).")
        {
            oldArgument,
            newArgument,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new ConvertRequest(parseResult.GetValue(oldArgument)!, parseResult.GetValue(newArgument)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]convert: no clfg.zip found at '{request.OldInputPath}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (result.AlreadyCurrentVersion)
            {
                console.MarkupLineInterpolated($"[yellow]convert: '{request.OldInputPath}' is already schemaVersion {result.OldSchemaVersion} - nothing to migrate.[/]");
                return (int)ExitCode.Success;
            }

            console.MarkupLineInterpolated($"[green]convert: migrated {result.NodeCount} node(s) from schemaVersion {result.OldSchemaVersion} to {result.NewSchemaVersion}.[/]");
            if (result.UnresolvedReferenceCount > 0)
            {
                console.MarkupLineInterpolated($"[yellow]convert: {result.UnresolvedReferenceCount} reference(s) to a symbol with no matching node in the old report could not be assembly-qualified and were left unchanged (re-run 'analyze' on the original source to close this gap).[/]");
            }

            return (int)ExitCode.Success;
        });

        return command;
    }
}
