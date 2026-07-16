using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class DiffCommand
{
    public static Command Build(DiffUseCase useCase, IAnsiConsole console)
    {
        var oldArgument = new Argument<string>("old")
        {
            Description = "Older CLFG report directory or clfg.zip file.",
        };
        var newArgument = new Argument<string>("new")
        {
            Description = "Newer CLFG report directory or clfg.zip file.",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "markdown|json",
            DefaultValueFactory = _ => "markdown",
        };

        var command = new Command("diff", "Compare two CLFG reports: added/removed nodes and edges, dead-code deltas.")
        {
            oldArgument,
            newArgument,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new DiffRequest(parseResult.GetValue(oldArgument)!, parseResult.GetValue(newArgument)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.OldInputFound || !result.NewInputFound)
            {
                var missing = !result.OldInputFound ? request.OldInputPath : request.NewInputPath;
                console.MarkupLineInterpolated($"[red]diff: no clfg.zip found at '{missing}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            var format = parseResult.GetValue(formatOption)!;
            Console.Out.WriteLine(format == "json" ? JsonSerializer.Serialize(result, JsonOutputOptions) : ToMarkdown(result));
            return (int)ExitCode.Success;
        });

        return command;
    }

    private static string ToMarkdown(DiffResult result)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# CLFG diff");
        sb.AppendLine();
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Nodes: +{result.AddedNodes.Count} / -{result.RemovedNodes.Count}");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Edges: +{result.AddedEdgeCount} / -{result.RemovedEdgeCount}");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Newly dead: {result.NewlyDeadCode.Count}");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- No longer dead: {result.NoLongerDeadCode.Count}");

        AppendSection(sb, "Added nodes", result.AddedNodes);
        AppendSection(sb, "Removed nodes", result.RemovedNodes);
        AppendSection(sb, "Newly dead code", result.NewlyDeadCode);
        AppendSection(sb, "No longer dead code", result.NoLongerDeadCode);

        return sb.ToString();
    }

    private static void AppendSection(System.Text.StringBuilder sb, string title, IReadOnlyList<string> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"## {title}");
        foreach (var item in items)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- {item}");
        }
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
