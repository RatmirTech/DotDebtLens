using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class FeatureFlagsCommand
{
    public static Command Build(FeatureFlagsUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|json",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("feature-flags", "Feature flags detected in code (IsEnabled/IsEnabledAsync), cross-referenced against appsettings*.json.")
        {
            inputOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new FeatureFlagsRequest(parseResult.GetValue(inputOption)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]feature-flags: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (parseResult.GetValue(formatOption) == "json")
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(result, JsonOutputOptions));
                return (int)ExitCode.Success;
            }

            if (result.Flags.Count == 0)
            {
                console.MarkupLine("[green]No IsEnabled/IsEnabledAsync feature-flag checks found.[/]");
                return (int)ExitCode.Success;
            }

            var table = new Table().Border(TableBorder.Rounded).Title("Feature flags");
            table.AddColumn("Flag");
            table.AddColumn("Verdict");
            table.AddColumn("Environments");
            table.AddColumn("Gates");
            foreach (var flag in result.Flags)
            {
                var environments = string.Join(", ", flag.EnvironmentValues.Select(kv => $"{kv.Key}={kv.Value}"));
                table.AddRow(Markup.Escape(flag.Name), flag.Verdict, Markup.Escape(environments), flag.GateNodeIds.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            console.Write(table);
            return (int)ExitCode.Success;
        });

        return command;
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
