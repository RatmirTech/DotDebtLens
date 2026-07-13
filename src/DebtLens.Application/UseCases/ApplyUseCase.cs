using System.Text.Json;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: `apply changeset.json`. --dry-run-only in this build by explicit product
/// decision (a source-mutating command was scoped down pending separate sign-off - see
/// docs/limitations.md): this reads and previews a changeset, it never opens a Roslyn
/// Workspace/DocumentEditor and never writes to a .cs file. A future build that adds real
/// application would keep this preview path and add a second, explicitly-confirmed write path
/// alongside it - not replace this one.
/// </summary>
public sealed class ApplyUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<ApplyResult> ExecuteAsync(ApplyRequest request, CancellationToken cancellationToken)
    {
        if (!File.Exists(request.ChangesetPath))
        {
            return new ApplyResult(false, null);
        }

        var json = await File.ReadAllTextAsync(request.ChangesetPath, cancellationToken).ConfigureAwait(false);
        var changeset = JsonSerializer.Deserialize<Changeset>(json, JsonOptions);
        return new ApplyResult(changeset is not null, changeset);
    }
    #pragma warning restore CA1822

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
}
