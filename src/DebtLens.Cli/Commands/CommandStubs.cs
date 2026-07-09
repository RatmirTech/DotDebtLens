using System.CommandLine;

namespace DebtLens.Cli.Commands;

/// <summary>
/// Stage 0 wires up the command surface (names, options, --help) with no analysis logic behind it.
/// Handlers are filled in as later plan stages land the pipeline they front. `analyze` and
/// `obsolete-report` moved to their own files once they got real implementations.
/// </summary>
internal static class CommandStubs
{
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
