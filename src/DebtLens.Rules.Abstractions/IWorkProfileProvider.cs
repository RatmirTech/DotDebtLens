namespace DebtLens.Rules.Abstractions;

/// <summary>
/// ROADMAP-post-mvp.md 0.5: a declarative set of homogeneous work-unit categories. Moved here from
/// `DebtLens.Application.Estimation` in train 1.0 so a custom <see cref="IWorkProfileProvider"/> can
/// return one without depending on the Application layer. Money is never a unit here - only hours and
/// capacity.
/// </summary>
public sealed record WorkCategory(string Name, string Description);

public sealed record WorkProfile(string Name, IReadOnlyList<WorkCategory> Categories);

/// <summary>
/// ROADMAP-post-mvp.md train 1.0 SDK: extension point for a custom work profile. `estimate --profile
/// &lt;name&gt;` resolves a built-in name, then a file path, then any registered
/// <see cref="IWorkProfileProvider"/> (see `EstimateUseCase`'s constructor) - in that order. No
/// assembly-scanning/plugin-discovery mechanism exists here; a caller registers a provider instance
/// directly.
/// </summary>
public interface IWorkProfileProvider
{
    WorkProfile GetProfile();
}
