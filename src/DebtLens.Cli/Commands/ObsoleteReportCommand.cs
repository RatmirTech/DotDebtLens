using System.CommandLine;
using System.Text;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class ObsoleteReportCommand
{
    public static Command Build(ObsoleteReportUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var groupByOption = new Option<string>("--group-by")
        {
            Description = "reason|project|namespace",
            DefaultValueFactory = _ => "reason",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|json|md",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("obsolete-report", "Inventory [Obsolete] symbols with reasons and remaining consumers.")
        {
            inputOption,
            groupByOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new ObsoleteReportRequest(
                parseResult.GetValue(inputOption)!,
                parseResult.GetValue(groupByOption)!);

            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]obsolete-report: no clfg.zip found at '{request.InputPath}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            var format = parseResult.GetValue(formatOption)!;
            switch (format)
            {
                case "json":
                    // Not console.WriteLine: IAnsiConsole word-wraps at terminal width, which
                    // silently corrupts long JSON lines with a real inserted newline.
                    Console.Out.WriteLine(ToJson(result));
                    break;
                case "md":
                    Console.Out.WriteLine(ToMarkdown(result));
                    break;
                default:
                    RenderTable(console, result);
                    break;
            }

            return (int)ExitCode.Success;
        });

        return command;
    }

    private static void RenderTable(IAnsiConsole console, ObsoleteReportResult result)
    {
        if (result.TotalCount == 0)
        {
            // "[Obsolete]" would be misparsed as an (unknown) Spectre style tag if written literally
            // inside markup - "[[" / "]]" is Spectre's own escape for a literal bracket.
            console.MarkupLine("[green]No [[Obsolete]] symbols found.[/]");
            return;
        }

        foreach (var group in result.Groups)
        {
            console.MarkupLineInterpolated($"[bold]{group.Key}[/] ({group.Findings.Count})");

            var table = new Table().Border(TableBorder.Rounded);
            table.AddColumn("Symbol");
            table.AddColumn("Kind");
            table.AddColumn("Project");
            table.AddColumn("Error?");
            table.AddColumn("Consumers");

            foreach (var finding in group.Findings)
            {
                table.AddRow(
                    finding.Id,
                    finding.Kind,
                    finding.Project ?? "-",
                    finding.IsError ? "yes" : "no",
                    finding.Consumers.Count == 0 ? "(none)" : string.Join(", ", finding.Consumers));
            }

            console.Write(table);
        }

        console.MarkupLineInterpolated($"[grey]{result.TotalCount} obsolete symbol(s) total.[/]");
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };

    private static string ToJson(ObsoleteReportResult result) => JsonSerializer.Serialize(result, JsonOutputOptions);

    private static string ToMarkdown(ObsoleteReportResult result)
    {
        var sb = new StringBuilder();
        foreach (var group in result.Groups)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"## {group.Key} ({group.Findings.Count})");
            sb.AppendLine();
            sb.AppendLine("| Symbol | Kind | Project | Error? | Consumers |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var finding in group.Findings)
            {
                var consumers = finding.Consumers.Count == 0 ? "(none)" : string.Join(", ", finding.Consumers);
                sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"| {finding.Id} | {finding.Kind} | {finding.Project ?? "-"} | {(finding.IsError ? "yes" : "no")} | {consumers} |");
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }
}
