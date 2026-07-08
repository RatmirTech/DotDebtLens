using System.CommandLine;

namespace DebtLens.Cli.Commands;

/// <summary>
/// Stage 0 wires up the command surface (names, options, --help) with no analysis logic behind it.
/// Handlers are filled in as later plan stages land the pipeline they front.
/// </summary>
internal static class CommandStubs
{
    public static Command BuildAnalyzeCommand()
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

        var command = new Command("analyze", "Load a .sln, build the code flow graph and write a CLFG report.")
        {
            solutionArgument,
            outputOption,
            tfmOption,
            includeTestsOption,
            excludeOption,
            snippetsOption,
            verbosityOption,
        };

        command.SetAction(_ =>
        {
            Console.Error.WriteLine("analyze: not implemented yet (plan stage 1+).");
            return Task.FromResult((int)ExitCode.AnalysisError);
        });

        return command;
    }

    public static Command BuildDeadCodeCommand()
    {
        var inputOption = new Option<FileSystemInfo>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => new DirectoryInfo("./.debtlens/"),
        };
        var rootsOption = new Option<string>("--roots")
        {
            Description = "auto|entrypoints|public-api",
            DefaultValueFactory = _ => "auto",
        };
        var minConfidenceOption = new Option<string>("--min-confidence")
        {
            Description = "high|medium|low",
            DefaultValueFactory = _ => "high",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|sarif|json",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("dead-code", "Report unreachable code from the CLFG graph.")
        {
            inputOption,
            rootsOption,
            minConfidenceOption,
            formatOption,
        };

        command.SetAction(_ =>
        {
            Console.Error.WriteLine("dead-code: not implemented yet (plan stage 5).");
            return Task.FromResult((int)ExitCode.AnalysisError);
        });

        return command;
    }

    public static Command BuildObsoleteReportCommand()
    {
        var inputOption = new Option<FileSystemInfo>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => new DirectoryInfo("./.debtlens/"),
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

        command.SetAction(_ =>
        {
            Console.Error.WriteLine("obsolete-report: not implemented yet (plan stage 3).");
            return Task.FromResult((int)ExitCode.AnalysisError);
        });

        return command;
    }

    public static Command BuildFlowCommand()
    {
        var inputOption = new Option<FileSystemInfo>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => new DirectoryInfo("./.debtlens/"),
        };
        var entryOption = new Option<string>("--entry")
        {
            Description = "Entry point: symbol name, doc-comment ID, or route (\"GET /api/orders/{id}\").",
            Required = true,
        };
        var depthOption = new Option<int>("--depth")
        {
            Description = "0 = to the leaves.",
            DefaultValueFactory = _ => 0,
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "mermaid|json|clfg",
            DefaultValueFactory = _ => "mermaid",
        };

        var command = new Command("flow", "Export one execution chain from a given entry point.")
        {
            inputOption,
            entryOption,
            depthOption,
            formatOption,
        };

        command.SetAction(_ =>
        {
            Console.Error.WriteLine("flow: not implemented yet (plan stage 4).");
            return Task.FromResult((int)ExitCode.AnalysisError);
        });

        return command;
    }
}

internal enum Verbosity
{
    Quiet,
    Normal,
    Diag,
}
