using DebtLens.Core.Summary;
using Microsoft.CodeAnalysis;

namespace DebtLens.Workspace;

/// <summary>
/// Classification rules from skills/debtlens-cli-development/SKILL.md § Workspace:
/// test = references xunit/nunit/mstest; executable = OutputType Exe or Microsoft.NET.Sdk.Web
/// (ASP.NET Core apps also compile as OutputKind.*Application); everything else = library.
/// </summary>
public static class ProjectClassifier
{
    private static readonly string[] TestFrameworkAssemblyMarkers =
    [
        "xunit.core",
        "xunit.assert",
        "nunit.framework",
        "Microsoft.VisualStudio.TestPlatform.TestFramework",
    ];

    public static ProjectKind Classify(Project project)
    {
        if (IsTestProject(project))
        {
            return ProjectKind.Test;
        }

        var outputKind = project.CompilationOptions?.OutputKind;
        var isExecutable = outputKind is OutputKind.ConsoleApplication or OutputKind.WindowsApplication;

        return isExecutable ? ProjectKind.Executable : ProjectKind.Library;
    }

    private static bool IsTestProject(Project project) =>
        project.MetadataReferences.Any(reference =>
            TestFrameworkAssemblyMarkers.Any(marker =>
                reference.Display?.Contains(marker, StringComparison.OrdinalIgnoreCase) == true));
}
