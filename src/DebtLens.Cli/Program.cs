using System.CommandLine;
using DebtLens.Application;
using DebtLens.Application.UseCases;
using DebtLens.Cli.Commands;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console;

namespace DebtLens.Cli;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var services = new ServiceCollection();
        services.AddSingleton(AnsiConsole.Console);
        services.AddDebtLensApplication();
        using var serviceProvider = services.BuildServiceProvider();

        var console = serviceProvider.GetRequiredService<IAnsiConsole>();
        var analyzeUseCase = serviceProvider.GetRequiredService<AnalyzeUseCase>();
        var obsoleteReportUseCase = serviceProvider.GetRequiredService<ObsoleteReportUseCase>();
        var flowUseCase = serviceProvider.GetRequiredService<FlowUseCase>();
        var deadCodeUseCase = serviceProvider.GetRequiredService<DeadCodeUseCase>();
        var packageImpactUseCase = serviceProvider.GetRequiredService<PackageImpactUseCase>();
        var exclusiveUseCase = serviceProvider.GetRequiredService<ExclusiveUseCase>();
        var diffUseCase = serviceProvider.GetRequiredService<DiffUseCase>();
        var satdUseCase = serviceProvider.GetRequiredService<SatdUseCase>();
        var obsoleteCascadeUseCase = serviceProvider.GetRequiredService<ObsoleteCascadeUseCase>();
        var applyUseCase = serviceProvider.GetRequiredService<ApplyUseCase>();
        var aiReportUseCase = serviceProvider.GetRequiredService<AiReportUseCase>();
        var gateUseCase = serviceProvider.GetRequiredService<GateUseCase>();
        var importUsageUseCase = serviceProvider.GetRequiredService<ImportUsageUseCase>();
        var mergeAnnotationsUseCase = serviceProvider.GetRequiredService<MergeAnnotationsUseCase>();
        var staleUseCase = serviceProvider.GetRequiredService<StaleUseCase>();
        var featureFlagsUseCase = serviceProvider.GetRequiredService<FeatureFlagsUseCase>();
        var estimateUseCase = serviceProvider.GetRequiredService<EstimateUseCase>();
        var ratesUseCase = serviceProvider.GetRequiredService<RatesUseCase>();
        var calibrateUseCase = serviceProvider.GetRequiredService<CalibrateUseCase>();
        var interestUseCase = serviceProvider.GetRequiredService<InterestUseCase>();
        var convertUseCase = serviceProvider.GetRequiredService<ConvertUseCase>();

        var rootCommand = new RootCommand("debtlens — static technical-debt analysis for .NET solutions.")
        {
            AnalyzeCommand.Build(analyzeUseCase, console),
            DeadCodeCommand.Build(deadCodeUseCase, console),
            ObsoleteReportCommand.Build(obsoleteReportUseCase, console),
            FlowCommand.Build(flowUseCase, console),
            PackageImpactCommand.Build(packageImpactUseCase, console),
            ExclusiveCommand.Build(exclusiveUseCase, console),
            DiffCommand.Build(diffUseCase, console),
            SatdCommand.Build(satdUseCase, console),
            ObsoleteCascadeCommand.Build(obsoleteCascadeUseCase, console),
            ApplyCommand.Build(applyUseCase, console),
            AiReportCommand.Build(aiReportUseCase, console),
            GateCommand.Build(gateUseCase, console),
            ImportUsageCommand.Build(importUsageUseCase, console),
            MergeAnnotationsCommand.Build(mergeAnnotationsUseCase, console),
            StaleCommand.Build(staleUseCase, console),
            FeatureFlagsCommand.Build(featureFlagsUseCase, console),
            EstimateCommand.Build(estimateUseCase, console),
            RatesCommand.Build(ratesUseCase, console),
            CalibrateCommand.Build(calibrateUseCase, console),
            InterestCommand.Build(interestUseCase, console),
            ConvertCommand.Build(convertUseCase, console),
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
