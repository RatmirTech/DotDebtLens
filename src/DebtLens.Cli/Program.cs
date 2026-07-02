using System.CommandLine;
using DebtLens.Cli.Commands;

namespace DebtLens.Cli;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var rootCommand = new RootCommand("debtlens — static technical-debt analysis for .NET solutions.")
        {
            CommandStubs.BuildAnalyzeCommand(),
            CommandStubs.BuildDeadCodeCommand(),
            CommandStubs.BuildObsoleteReportCommand(),
            CommandStubs.BuildFlowCommand(),
        };

        var configuration = new InvocationConfiguration
        {
            // AC-11: Ctrl+C must finish the process within 5s without leaving partially-written files.
            ProcessTerminationTimeout = TimeSpan.FromSeconds(5),
        };

        try
        {
            var parseResult = rootCommand.Parse(args);
            if (parseResult.Errors.Count > 0)
            {
                foreach (var error in parseResult.Errors)
                {
                    Console.Error.WriteLine(error.Message);
                }

                return (int)ExitCode.InvalidArguments;
            }

            return await parseResult.InvokeAsync(configuration);
        }
        catch (OperationCanceledException)
        {
            return (int)ExitCode.AnalysisError;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"debtlens: {ex.Message}");
            if (args.Contains("--verbosity") && args.Contains("diag"))
            {
                Console.Error.WriteLine(ex.StackTrace);
            }

            return (int)ExitCode.AnalysisError;
        }
    }
}
