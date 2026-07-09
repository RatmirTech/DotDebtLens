using Microsoft.Build.Locator;

namespace DebtLens.Workspace;

/// <summary>
/// MSBuildLocator must run before the CLR loads any Microsoft.Build.* assembly, i.e. before the
/// first MSBuildWorkspace is created anywhere in the process - not necessarily before Main. Calling
/// it lazily here, right before WorkspaceLoader creates its first MSBuildWorkspace, satisfies that
/// as long as nothing upstream touches Microsoft.Build types first (Cli/Application never do).
/// </summary>
public static class WorkspaceBootstrap
{
    private static readonly object Gate = new();
    private static bool _registered;

    public static void EnsureRegistered()
    {
        if (_registered)
        {
            return;
        }

        lock (Gate)
        {
            if (_registered)
            {
                return;
            }

            if (!MSBuildLocator.IsRegistered)
            {
                MSBuildLocator.RegisterDefaults();
            }

            _registered = true;
        }
    }
}
