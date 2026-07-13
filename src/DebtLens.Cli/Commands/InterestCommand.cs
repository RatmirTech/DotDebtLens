using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class InterestCommand
{
    public static Command Build(InterestUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/). Needs 'analyze --churn' to have been run for the churn signal.",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var nodeOption = new Option<string>("--node")
        {
            Description = "Node id to evaluate.",
            Required = true,
        };
        var hoursPerTouchOption = new Option<double>("--hours-per-touch")
        {
            Description = "Assumed friction hours per git commit touching this node's file, converted to hours/week via churn30.",
            DefaultValueFactory = _ => 0.5,
        };
        var surveyOption = new Option<string?>("--survey")
        {
            Description = "CSV with header project,hoursPerWeek - a weekly self-reported-friction survey, summed with the churn proxy.",
        };
        var principalOption = new Option<double?>("--principal-hours")
        {
            Description = "P50 hours from a prior 'estimate' run - adds a payback-in-weeks figure (principal / interest-per-week).",
        };

        var command = new Command("interest", "Интерес долга I(d): churn-proxy (+ optional survey) hours/week of ongoing friction, and payback weeks against a given principal.")
        {
            inputOption,
            nodeOption,
            hoursPerTouchOption,
            surveyOption,
            principalOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new InterestRequest(
                parseResult.GetValue(inputOption)!,
                parseResult.GetValue(nodeOption)!,
                parseResult.GetValue(hoursPerTouchOption),
                parseResult.GetValue(surveyOption),
                parseResult.GetValue(principalOption));

            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]interest: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.NodeFound)
            {
                console.MarkupLineInterpolated($"[red]interest: no node '{Markup.Escape(request.NodeId)}' in this report.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.HasChurnData)
            {
                console.MarkupLine("[yellow]No churn data on this node - re-run 'debtlens analyze --churn' for the churn-proxy signal.[/]");
            }

            console.MarkupLineInterpolated($"Churn interest: {result.ChurnInterestPerWeek:0.##} h/week    Survey interest: {result.SurveyInterestPerWeek:0.##} h/week    [bold]Total[/]: {result.TotalInterestPerWeek:0.##} h/week");
            if (result.PaybackWeeks is not null)
            {
                console.MarkupLineInterpolated($"[bold]Payback[/]: {result.PaybackWeeks:0.#} weeks");
            }

            return (int)ExitCode.Success;
        });

        return command;
    }
}
