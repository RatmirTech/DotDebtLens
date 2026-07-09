using System.Reflection;

namespace DebtLens.Application;

/// <summary>
/// Read from assembly metadata so every report's manifest/summary carries the exact build that
/// produced it. Stage 6 wires informational version to the git tag via MinVer at pack time.
/// </summary>
public static class ToolVersion
{
    public static string Current { get; } =
        typeof(ToolVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(ToolVersion).Assembly.GetName().Version?.ToString()
        ?? "0.0.0-dev";
}
