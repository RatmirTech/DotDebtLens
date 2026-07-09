using System.CommandLine;

namespace DebtLens.Cli.Commands;

/// <summary>
/// Stage 0 wires up the command surface (names, options, --help) with no analysis logic behind it.
/// Handlers are filled in as later plan stages land the pipeline they front. `analyze`,
/// `obsolete-report`, and `flow` moved to their own files once they got real implementations.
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
}
