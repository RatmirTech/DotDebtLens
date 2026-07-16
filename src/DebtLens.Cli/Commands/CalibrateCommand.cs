using System.CommandLine;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class CalibrateCommand
{
    public static Command Build(CalibrateUseCase useCase, IAnsiConsole console)
    {
        var actualsArgument = new Argument<string>("actuals-csv")
        {
            Description = "CSV with header category,estimatedHours,actualHours - one row per closed task.",
        };
        var ratesOption = new Option<string>("--rates")
        {
            Description = "Path to rates.json to update.",
            DefaultValueFactory = _ => "./.debtlens/rates.json",
        };

        var command = new Command("calibrate", "Re-derive rates from actual hours of closed tasks and publish a calibration report (MMRE, P80 coverage).")
        {
            actualsArgument,
            ratesOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new CalibrateRequest(parseResult.GetValue(ratesOption)!, parseResult.GetValue(actualsArgument)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.ActualsFound)
            {
                console.MarkupLineInterpolated($"[red]calibrate: actuals file not found: '{Markup.Escape(request.ActualsPath)}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            console.MarkupLineInterpolated($"[bold]Calibration report[/] - {result.ClosedTaskCount} closed task(s)");
            console.MarkupLineInterpolated($"MMRE: {result.MeanMagnitudeOfRelativeError:0.###}    P80 coverage: {result.P80Coverage:P0}");

            var table = new Table().Border(TableBorder.Rounded).Title("Updated rates");
            table.AddColumn("Category");
            table.AddColumn("Samples");
            table.AddColumn("Optimistic");
            table.AddColumn("Most likely");
            table.AddColumn("Pessimistic");
            foreach (var category in result.Categories)
            {
                table.AddRow(Markup.Escape(category.Category), category.SampleCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    category.NewOptimistic.ToString("0.##"), category.NewMostLikely.ToString("0.##"), category.NewPessimistic.ToString("0.##"));
            }

            console.Write(table);
            return (int)ExitCode.Success;
        });

        return command;
    }
}
