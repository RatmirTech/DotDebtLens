using DebtLens.Application.UseCases;
using DebtLens.Workspace;
using Microsoft.Extensions.DependencyInjection;

namespace DebtLens.Application;

/// <summary>
/// Cli must only depend on Application (AGENTS.md §5); it must not new up or register Workspace/
/// Analysis/Reachability/Formats types itself. This extension is the one place that is allowed to
/// know about all of them, so Program.cs can stay a one-line composition root call.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddDebtLensApplication(this IServiceCollection services)
    {
        services.AddSingleton<WorkspaceLoader>();
        services.AddSingleton<AnalyzeUseCase>();
        services.AddSingleton<ObsoleteReportUseCase>();
        services.AddSingleton<FlowUseCase>();
        services.AddSingleton<DeadCodeUseCase>();
        services.AddSingleton<PackageImpactUseCase>();
        services.AddSingleton<ExclusiveUseCase>();
        services.AddSingleton<DiffUseCase>();
        services.AddSingleton<SatdUseCase>();
        services.AddSingleton<ObsoleteCascadeUseCase>();
        services.AddSingleton<ApplyUseCase>();
        services.AddSingleton<AiReportUseCase>();
        services.AddSingleton<GateUseCase>();
        services.AddSingleton<ImportUsageUseCase>();
        services.AddSingleton<MergeAnnotationsUseCase>();
        services.AddSingleton<StaleUseCase>();
        services.AddSingleton<FeatureFlagsUseCase>();
        services.AddSingleton<EstimateUseCase>();
        services.AddSingleton<RatesUseCase>();
        services.AddSingleton<CalibrateUseCase>();
        services.AddSingleton<InterestUseCase>();
        services.AddSingleton<ConvertUseCase>();
        services.AddSingleton<ConsumersUseCase>();
        services.AddSingleton<VerifyChangeSetUseCase>();
        return services;
    }
}
