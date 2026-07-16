using System.CommandLine;
using System.Text.Json;
using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli.Commands;

internal static class PackageImpactCommand
{
    public static Command Build(PackageImpactUseCase useCase, IAnsiConsole console)
    {
        var inputOption = new Option<string>("--input")
        {
            Description = "CLFG report directory or file (default: ./.debtlens/).",
            DefaultValueFactory = _ => "./.debtlens/",
        };
        var packageOption = new Option<string>("--package")
        {
            Description = "NuGet package id, e.g. Newtonsoft.Json.",
            Required = true,
        };
        var formatOption = new Option<string>("--format")
        {
            Description = "table|json",
            DefaultValueFactory = _ => "table",
        };

        var command = new Command("package-impact", "Footprint of one package: what uses it, and a layered removal plan.")
        {
            inputOption,
            packageOption,
            formatOption,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var request = new PackageImpactRequest(parseResult.GetValue(inputOption)!, parseResult.GetValue(packageOption)!);
            var result = await useCase.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

            if (!result.InputFound)
            {
                console.MarkupLineInterpolated($"[red]package-impact: no clfg.zip found at '{Markup.Escape(request.InputPath)}'. Run 'debtlens analyze' first.[/]");
                return (int)ExitCode.AnalysisError;
            }

            if (!result.PackageFound)
            {
                console.MarkupLineInterpolated($"[red]package-impact: '{Markup.Escape(request.PackageId)}' is not in this report's packages.json.[/]");
                return (int)ExitCode.AnalysisError;
            }

            var format = parseResult.GetValue(formatOption)!;
            if (format == "json")
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(result, JsonOutputOptions));
            }
            else
            {
                RenderTable(console, result);
            }

            return (int)ExitCode.Success;
        });

        return command;
    }

    private static void RenderTable(IAnsiConsole console, PackageImpactResult result)
    {
        // MarkupLineInterpolated treats any '[' / ']' - including ones from interpolated data, not
        // just literal ones in the format string - as a markup tag; Markup.Escape guards project
        // names that might contain them (rare, but a raw crash on a valid analyze output is worse).
        var referencedBy = Markup.Escape(string.Join(", ", result.ReferencingProjects));
        console.MarkupLineInterpolated($"[bold]{result.PackageId}[/] {result.Version} ({(result.Transitive ? "transitive" : "direct")}) - usageCount {result.UsageCount}, referenced by [[{referencedBy}]]");

        var siteTable = new Table().Border(TableBorder.Rounded).Title("Usage sites");
        siteTable.AddColumn("Node");
        siteTable.AddColumn("Kind");
        siteTable.AddColumn("Location");

        foreach (var site in result.TypeSites.Concat(result.CallSites))
        {
            siteTable.AddRow(Markup.Escape(site.NodeId), site.NodeKind, site.File is null ? "-" : Markup.Escape($"{site.File}:{site.Line}"));
        }

        console.Write(siteTable);

        if (result.RemovalLayers.Count == 0)
        {
            console.MarkupLine("[grey]No affected types (only framework-level usage was found).[/]");
            return;
        }

        console.MarkupLine("[bold]Removal layers[/] (tackle in order; a layer with 2+ types is a cycle that must move together):");
        for (var i = 0; i < result.RemovalLayers.Count; i++)
        {
            console.MarkupLineInterpolated($"  {i + 1}. {Markup.Escape(string.Join(", ", result.RemovalLayers[i]))}");
        }
    }

    private static readonly JsonSerializerOptions JsonOutputOptions = new() { WriteIndented = true };
}
