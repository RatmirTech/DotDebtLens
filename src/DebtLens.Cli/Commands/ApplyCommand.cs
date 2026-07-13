using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class ApplyCommand
{
    public static Command Build(ApplyUseCase useCase, IAnsiConsole console)
    {
        var changesetArgument = new Argument<string>("changeset")
        {
            Description = "Path to a changeset.json produced by 'obsolete-cascade'.",
        };

        var command = new Command(
            "apply",
            "Preview a changeset. Always dry-run in this build: never opens a Roslyn workspace, never writes a .cs file (see docs/limitations.md).")
        {
            changesetArgument,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new ApplyRequest(parseResult.GetValue(changesetArgument)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.ChangesetFound || result.Changeset is null)
            {
                console.MarkupLineInterpolated($"[red]apply: could not read changeset '{Markup.Escape(request.ChangesetPath)}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            var pending = result.Changeset.Entries.Where(e => !e.AlreadyObsolete).ToList();
            console.MarkupLineInterpolated($"[yellow]DRY RUN[/] - apply does not modify source files in this build. Would add [[Obsolete(\"{Markup.Escape(result.Changeset.Reason)}\")]] to {pending.Count} symbol(s):");

            foreach (var entry in pending)
            {
                console.MarkupLineInterpolated($"  {Markup.Escape(entry.NodeId)} ({(entry.File is null ? "-" : Markup.Escape($"{entry.File}:{entry.Line}"))})");
            }

            if (pending.Count < result.Changeset.Entries.Count)
            {
                console.MarkupLineInterpolated($"[grey]{result.Changeset.Entries.Count - pending.Count} symbol(s) already [[Obsolete]] - skipped.[/]");
            }

            return (int)ExitCode.Success;
        });

        return command;
    }
}
