using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class ObsoleteCascadeCommand
{
    public static Command Build(ObsoleteCascadeUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var rootOption = new Option<string>("--root")
        {
            Description = "Node id to deprecate (see nodes-*.json / dead-code / flow output).",
            Required = true,
        };
        var reasonOption = new Option<string>("--reason")
        {
            Description = "Text to put in [Obsolete(\"...\")].",
            Required = true,
        };
        var outputOption = new Option<string>("--output")
        {
            Description = "Where to write changeset.json.",
            DefaultValueFactory = _ => "./.debtlens/changeset.json",
        };

        var command = new Command(
            "obsolete-cascade",
            "Propose [Obsolete] for a root symbol and everything exclusively reachable from it. Always dry-run: writes changeset.json, never edits source (see docs/limitations.md).")
        {
            inputOption,
            rootOption,
            reasonOption,
            outputOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new ObsoleteCascadeRequest(
                parseResult.GetValue(inputOption)!,
                parseResult.GetValue(rootOption)!,
                parseResult.GetValue(reasonOption)!,
                parseResult.GetValue(outputOption)!);

            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]obsolete-cascade: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.RootFound || result.Changeset is null)
            {
                console.MarkupLineInterpolated($"[red]obsolete-cascade: no node '{Markup.Escape(request.RootId)}' in this report.[/]");
                return (int)ExitCode.AnalysisError;
            }

            var alreadyObsolete = result.Changeset.Entries.Count(e => e.AlreadyObsolete);
            console.MarkupLineInterpolated($"[yellow]DRY RUN[/] - wrote {Markup.Escape(request.ChangesetOutputPath)}: {result.Changeset.Entries.Count} symbol(s) proposed for [[Obsolete]] ({alreadyObsolete} already marked). No source file was modified.");

            var table = new Table().Border(TableBorder.Rounded).Title("Proposed changeset");
            table.AddColumn("Node");
            table.AddColumn("Kind");
            table.AddColumn("Location");
            table.AddColumn("Already Obsolete");
            foreach (var entry in result.Changeset.Entries)
            {
                table.AddRow(Markup.Escape(entry.NodeId), entry.Kind, entry.File is null ? "-" : Markup.Escape($"{entry.File}:{entry.Line}"), entry.AlreadyObsolete ? "yes" : "no");
            }

            console.Write(table);
            return (int)ExitCode.Success;
        });

        return command;
    }
}
