using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class GateCommand
{
    public static Command Build(GateUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var policyOption = new Option<string>("--policy")
        {
            Description = "Path to policy.json (thresholds + optional ratchet - see docs/limitations.md for why JSON, not the roadmap's policy.yml).",
            Required = true,
        };
        var junitOption = new Option<string?>("--junit")
        {
            Description = "Write a JUnit-style XML report to this path (for CI test-result integration).",
        };
        var markdownOption = new Option<string?>("--summary-markdown")
        {
            Description = "Write a markdown summary to this path (for $GITHUB_STEP_SUMMARY-style CI integration).",
        };
        var sarifOption = new Option<string?>("--sarif")
        {
            Description = "Write DL0008 BannedPackage findings (policy.json's bannedPackages) to this SARIF path.",
        };

        var command = new Command("gate", "Evaluate a CLFG report against a policy: absolute thresholds and/or a never-regress ratchet baseline. Exit code is 1 on failure.")
        {
            inputOption,
            policyOption,
            junitOption,
            markdownOption,
            sarifOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new GateRequest(parseResult.GetValue(inputOption)!, parseResult.GetValue(policyOption)!, parseResult.GetValue(junitOption), parseResult.GetValue(sarifOption));
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.PolicyFound)
            {
                console.MarkupLineInterpolated($"[red]gate: no policy file at '{Markup.Escape(request.PolicyPath)}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            var table = new Table().Border(TableBorder.Rounded).Title("Gate checks");
            table.AddColumn("Check");
            table.AddColumn("Result");
            table.AddColumn("Detail");
            foreach (var check in result.Checks)
            {
                table.AddRow(check.Name, check.Passed ? "[green]pass[/]" : "[red]FAIL[/]", Markup.Escape(check.Detail));
            }

            console.Write(table);

            if (result.BaselineWritten)
            {
                console.MarkupLine("[yellow]Ratchet baseline did not exist - wrote this run's metrics as the new baseline.[/]");
            }

            var markdownPath = parseResult.GetValue(markdownOption);
            if (markdownPath is not null)
            {
                await File.WriteAllTextAsync(markdownPath, ToMarkdown(result), cancellationToken).ConfigureAwait(false);
            }

            console.MarkupLine(result.Passed ? "[green]gate: passed.[/]" : "[red]gate: FAILED.[/]");
            return result.Passed ? (int)ExitCode.Success : (int)ExitCode.AnalysisError;
        });

        return command;
    }

    private static string ToMarkdown(GateResult result)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# DebtLens gate");
        sb.AppendLine();
        sb.AppendLine("| Check | Result | Detail |");
        sb.AppendLine("|---|---|---|");
        foreach (var check in result.Checks)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"| {check.Name} | {(check.Passed ? "pass" : "FAIL")} | {check.Detail} |");
        }

        return sb.ToString();
    }
}
