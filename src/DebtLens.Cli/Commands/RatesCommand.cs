using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class RatesCommand
{
    public static Command Build(RatesUseCase useCase, IAnsiConsole console)
    {
        var pathOption = new Option<string>("--path")
        {
            Description = "Path to rates.json.",
            DefaultValueFactory = _ => "./.debtlens/rates.json",
        };

        var command = new Command("rates", "Three-point (PERT) hourly rates per work category, used by 'estimate'.")
        {
            BuildSetSubcommand(useCase, console, pathOption),
            BuildListSubcommand(useCase, console, pathOption),
        };

        return command;
    }

    private static Command BuildSetSubcommand(RatesUseCase useCase, IAnsiConsole console, Option<string> pathOption)
    {
        var categoryArgument = new Argument<string>("category");
        var optimisticArgument = new Argument<double>("optimistic");
        var mostLikelyArgument = new Argument<double>("most-likely");
        var pessimisticArgument = new Argument<double>("pessimistic");

        var set = new Command("set", "Upsert a category's three-point hours-per-unit estimate.")
        {
            pathOption,
            categoryArgument,
            optimisticArgument,
            mostLikelyArgument,
            pessimisticArgument,
        };

        set.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new RatesSetRequest(
                parseResult.GetValue(pathOption)!,
                parseResult.GetValue(categoryArgument)!,
                parseResult.GetValue(optimisticArgument),
                parseResult.GetValue(mostLikelyArgument),
                parseResult.GetValue(pessimisticArgument));

            await useCase.SetAsync(request, cancellationToken).ConfigureAwait(false);
            console.MarkupLineInterpolated($"[green]rates: set '{Markup.Escape(request.Category)}' = ({request.Optimistic}, {request.MostLikely}, {request.Pessimistic}) h.[/]");
            return (int)ExitCode.Success;
        });

        return set;
    }

    private static Command BuildListSubcommand(RatesUseCase useCase, IAnsiConsole console, Option<string> pathOption)
    {
        var formatOption = new Option<string>("--format")
        {
            Description = "table|json",
            DefaultValueFactory = _ => "table",
        };

        var list = new Command("list", "List all rates.")
        {
            pathOption,
            formatOption,
        };

        list.SetAction(async (parseResult, cancellationToken) =>
        {
            var rates = await useCase.ListAsync(parseResult.GetValue(pathOption)!, cancellationToken).ConfigureAwait(false);

            if (parseResult.GetValue(formatOption) == "json")
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(rates, JsonOutputOptions));
                return (int)ExitCode.Success;
            }

            if (rates.Rates.Count == 0)
            {
                console.MarkupLine("[grey]No rates defined yet - use 'rates set'.[/]");
                return (int)ExitCode.Success;
            }

            var table = new Table().Border(TableBorder.Rounded).Title("Rates");
            table.AddColumn("Category");
            table.AddColumn("Optimistic");
            table.AddColumn("Most likely");
            table.AddColumn("Pessimistic");
            table.AddColumn("Updated");
            foreach (var rate in rates.Rates)
            {
                table.AddRow(Markup.Escape(rate.Category), rate.Optimistic.ToString("0.##"), rate.MostLikely.ToString("0.##"), rate.Pessimistic.ToString("0.##"), rate.UpdatedAt.ToString("u"));
            }

            console.Write(table);
            return (int)ExitCode.Success;
        });

        return list;
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
