using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class AnalyzeCommand
{
    public static Command Build(AnalyzeUseCase useCase, IAnsiConsole console)
    {
        var solutionArgument = new Argument<FileInfo>("solution")
        {
            Description = "Path to the .sln file to analyze.",
        };
        var outputOption = new Option<DirectoryInfo>("--output")
        {
            Description = "Directory to write clfg.zip, findings.sarif and summary.json to.",
            DefaultValueFactory = _ => new DirectoryInfo("./.debtlens/"),
        };
        var tfmOption = new Option<string?>("--tfm")
        {
            Description = "Target framework moniker to analyze when the solution multi-targets (default: highest net8.0+).",
        };
        var includeTestsOption = new Option<bool>("--include-tests")
        {
            Description = "Include test projects in the graph.",
            DefaultValueFactory = _ => true,
        };
        var excludeOption = new Option<string[]>("--exclude")
        {
            Description = "Glob exclusion pattern; repeatable.",
            AllowMultipleArgumentsPerToken = false,
        };
        var snippetsOption = new Option<bool>("--snippets")
        {
            Description = "Include source snippets in nodes (default: false — privacy).",
            DefaultValueFactory = _ => false,
        };
        var verbosityOption = new Option<Verbosity>("--verbosity")
        {
            Description = "Console output verbosity.",
            DefaultValueFactory = _ => Verbosity.Normal,
        };
        var satdPatternsOption = new Option<string[]>("--satd-patterns")
        {
            Description = "Comma-separated SATD comment markers, replacing (not merging with) the default TODO/FIXME/HACK/XXX/временно.",
            AllowMultipleArgumentsPerToken = false,
        };
        var churnOption = new Option<bool>("--churn")
        {
            Description = "Add git commit-count metrics (churn30/90/365) to method/property nodes. Off by default: churn depends on when you run analyze and how deep your checkout is, not just on source content, so it isn't part of the reproducible-by-default report.",
            DefaultValueFactory = _ => false,
        };

        var command = new Command("analyze", "Load a .sln, build the code flow graph and write a CLFG report.")
        {
            solutionArgument,
            outputOption,
            tfmOption,
            includeTestsOption,
            excludeOption,
            snippetsOption,
            verbosityOption,
            satdPatternsOption,
            churnOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var satdPatterns = parseResult.GetValue(satdPatternsOption);
            var request = new AnalyzeRequest(
                parseResult.GetValue(solutionArgument)!.FullName,
                parseResult.GetValue(outputOption)!.FullName,
                parseResult.GetValue(tfmOption),
                parseResult.GetValue(includeTestsOption),
                parseResult.GetValue(excludeOption) ?? [],
                parseResult.GetValue(snippetsOption),
                satdPatterns is { Length: > 0 } ? satdPatterns : null,
                parseResult.GetValue(churnOption));

            var verbosity = parseResult.GetValue(verbosityOption);
            var progress = new SpectreAnalysisProgress(console, verbosity);

            AnalyzeResult result;
            try
            {
                result = await useCase.ExecuteAsync(request, progress, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                console.MarkupLine("[yellow]analyze: cancelled.[/]");
                return (int)ExitCode.AnalysisError;
            }

            switch (result.Outcome)
            {
                case AnalyzeOutcome.Success:
                    console.MarkupLineInterpolated($"[green]analyze: {result.Summary!.Projects.Count} project(s) loaded, 0 degraded.[/]");
                    return (int)ExitCode.Success;
                case AnalyzeOutcome.Degraded:
                    console.MarkupLineInterpolated($"[yellow]analyze: degraded - {result.Summary!.DegradedProjects.Count} project(s) failed to compile.[/]");
                    return (int)ExitCode.Degraded;
                case AnalyzeOutcome.Failed:
                default:
                    console.MarkupLineInterpolated($"[red]analyze: {result.ErrorMessage}[/]");
                    return (int)ExitCode.AnalysisError;
            }
        });

        return command;
    }
}
