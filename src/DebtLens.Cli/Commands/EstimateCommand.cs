using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class EstimateCommand
{
    public static Command Build(EstimateUseCase useCase, IAnsiConsole console)
    {
        var profileOption = new Option<string>("--profile")
        {
            Description = "Built-in profile name (\"default\"|\"document-to-relational\") or a path to a WorkProfile JSON file.",
            DefaultValueFactory = _ => "default",
        };
        var scopeOption = new Option<string>("--scope")
        {
            Description = "A changeset.json (obsolete-cascade output) or a plain {\"category\": count} JSON file.",
            Required = true,
        };
        var ratesOption = new Option<string>("--rates")
        {
            Description = "Path to rates.json (see 'rates set').",
            DefaultValueFactory = _ => "./.debtlens/rates.json",
        };
        var samplesOption = new Option<int>("--samples")
        {
            Description = "Monte Carlo sample count.",
            DefaultValueFactory = _ => 10_000,
        };
        var capacityOption = new Option<string?>("--capacity")
        {
            Description = "\"people,hoursPerWeek\" (e.g. \"3,32\") - adds a P50/P80 weeks-to-complete figure.",
        };
        var seedOption = new Option<int?>("--seed")
        {
            Description = "Fixes the Monte Carlo random seed (deterministic output - mainly for tests).",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|json",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("estimate", "Monte Carlo hours estimate for a change-set, using three-point rates per work category. Never a single point number.")
        {
            profileOption,
            scopeOption,
            ratesOption,
            samplesOption,
            capacityOption,
            seedOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var (people, hoursPerWeek) = ParseCapacity(parseResult.GetValue(capacityOption));
            var request = new EstimateRequest(
                parseResult.GetValue(profileOption)!,
                parseResult.GetValue(scopeOption)!,
                parseResult.GetValue(ratesOption)!,
                parseResult.GetValue(samplesOption),
                people,
                hoursPerWeek,
                parseResult.GetValue(seedOption));

            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.ProfileFound)
            {
                console.MarkupLineInterpolated($"[red]estimate: unknown profile '{Markup.Escape(request.ProfileName)}' (not a built-in name and not a file).[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.ScopeFound)
            {
                console.MarkupLineInterpolated($"[red]estimate: scope file not found: '{Markup.Escape(request.ScopePath)}'.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.RatesFound)
            {
                console.MarkupLineInterpolated($"[red]estimate: rates file not found: '{Markup.Escape(request.RatesPath)}'. Run 'debtlens rates set' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (parseResult.GetValue(formatOption) == "json")
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(result, JsonOutputOptions));
                return (int)ExitCode.Success;
            }

            if (result.MissingRateCategories.Count > 0)
            {
                console.MarkupLineInterpolated($"[yellow]No rate defined for: {Markup.Escape(string.Join(", ", result.MissingRateCategories))} - those units were not counted.[/]");
            }

            console.MarkupLineInterpolated($"[bold]P50[/]: {result.P50Hours:0.#} h    [bold]P80[/]: {result.P80Hours:0.#} h");
            if (result.P50Weeks is not null)
            {
                console.MarkupLineInterpolated($"[bold]P50[/]: {result.P50Weeks:0.##} weeks    [bold]P80[/]: {result.P80Weeks:0.##} weeks (at the given capacity)");
            }

            return (int)ExitCode.Success;
        });

        return command;
    }

    private static (double? People, double? HoursPerWeek) ParseCapacity(string? capacity)
    {
        if (capacity is null)
        {
            return (null, null);
        }

        var parts = capacity.Split(',');
        if (parts.Length != 2 ||
            !double.TryParse(parts[0].Trim(), System.Globalization.CultureInfo.InvariantCulture, out var people) ||
            !double.TryParse(parts[1].Trim(), System.Globalization.CultureInfo.InvariantCulture, out var hours))
        {
            return (null, null);
        }

        return (people, hours);
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
