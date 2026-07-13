using System.Globalization;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.5: `interest --node &lt;id&gt;`.</summary>
public sealed class InterestUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<InterestResult> ExecuteAsync(InterestRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new InterestResult(false, false, false, 0, 0, 0, null);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);
        var node = graph.Nodes.FirstOrDefault(n => n.Id == request.NodeId);
        if (node is null)
        {
            return new InterestResult(true, false, false, 0, 0, 0, null);
        }

        var hasChurnData = node.Metrics?.Churn30 is not null;
        var touchesPerWeek = hasChurnData ? node.Metrics!.Churn30!.Value / (30.0 / 7.0) : 0;
        var churnInterest = touchesPerWeek * request.HoursPerTouch;

        var surveyInterest = 0.0;
        if (request.WeeklySurveyPath is not null && File.Exists(request.WeeklySurveyPath) && node.Project is not null)
        {
            surveyInterest = await ReadSurveyHoursAsync(request.WeeklySurveyPath, node.Project, cancellationToken).ConfigureAwait(false);
        }

        var totalInterest = churnInterest + surveyInterest;
        var paybackWeeks = request.PrincipalHours is > 0 && totalInterest > 0 ? request.PrincipalHours / totalInterest : (double?)null;

        return new InterestResult(true, true, hasChurnData, churnInterest, surveyInterest, totalInterest, paybackWeeks);
    }
    #pragma warning restore CA1822

    /// <summary>CSV header `project,hoursPerWeek` - a plain weekly self-reported-friction survey, summed if a project appears more than once (e.g. one row per respondent).</summary>
    private static async Task<double> ReadSurveyHoursAsync(string path, string project, CancellationToken cancellationToken)
    {
        var lines = await File.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false);
        var total = 0.0;
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var parts = lines[i].Split(',');
            if (parts.Length < 2 || !string.Equals(parts[0].Trim(), project, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            total += double.Parse(parts[1].Trim(), CultureInfo.InvariantCulture);
        }

        return total;
    }
}
