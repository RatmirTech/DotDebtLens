// Generates a synthetic solution for the AC-10 performance budget (mvp-cli.md §3: 50 projects,
// ~500 kLOC, full analyze <= 5 min, cached <= 60 s, RAM <= 4 GB on an 8-core machine). Not run by
// CI on every push - it's a manual/nightly benchmark tool (skill §Performance), not a hard-gated
// unit test: exact wall-clock budgets are too runner-dependent to assert reliably in xunit.
//
// Usage: dotnet run --project tools/SynthSolutionGenerator -- <outputDir> [projectCount] [classesPerProject] [methodsPerClass]

using System.Text;

var outputDir = args.Length > 0 ? args[0] : throw new ArgumentException("Usage: SynthSolutionGenerator <outputDir> [projectCount] [classesPerProject] [methodsPerClass]");
var projectCount = args.Length > 1 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 50;
var classesPerProject = args.Length > 2 ? int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture) : 40;
var methodsPerClass = args.Length > 3 ? int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 25;

Directory.CreateDirectory(outputDir);

var projectNames = Enumerable.Range(0, projectCount).Select(i => $"Synth.Project{i:D3}").ToList();

foreach (var (project, index) in projectNames.Select((p, i) => (p, i)))
{
    var projectDir = Path.Combine(outputDir, project);
    Directory.CreateDirectory(projectDir);

    var isFirst = index == 0;
    var isLast = index == projectCount - 1;
    var previousProject = isFirst ? null : projectNames[index - 1];

    WriteCsproj(projectDir, project, isFirst ? null : $"..\\{previousProject}\\{previousProject}.csproj", isLast);

    for (var classIndex = 0; classIndex < classesPerProject; classIndex++)
    {
        WriteClass(projectDir, project, classIndex, methodsPerClass, previousProject, isFirstClassOfProject: classIndex == 0);
    }

    if (isLast)
    {
        WriteProgram(projectDir, project);
    }
}

WriteSolution(outputDir, projectNames);

var totalMethods = projectCount * classesPerProject * methodsPerClass;
Console.WriteLine($"Generated {projectCount} projects, {classesPerProject} classes/project, {methodsPerClass} methods/class ({totalMethods} methods total) at {outputDir}");

static void WriteCsproj(string projectDir, string projectName, string? referenceCsprojPath, bool isExecutable)
{
    var sb = new StringBuilder();
    sb.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk\">");
    sb.AppendLine();
    sb.AppendLine("  <PropertyGroup>");
    sb.AppendLine("    <TargetFramework>net8.0</TargetFramework>");
    sb.AppendLine("    <Nullable>enable</Nullable>");
    sb.AppendLine("    <ImplicitUsings>enable</ImplicitUsings>");
    if (isExecutable)
    {
        sb.AppendLine("    <OutputType>Exe</OutputType>");
    }

    sb.AppendLine("  </PropertyGroup>");

    if (referenceCsprojPath is not null)
    {
        sb.AppendLine();
        sb.AppendLine("  <ItemGroup>");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"    <ProjectReference Include=\"{referenceCsprojPath}\" />");
        sb.AppendLine("  </ItemGroup>");
    }

    sb.AppendLine();
    sb.AppendLine("</Project>");

    File.WriteAllText(Path.Combine(projectDir, $"{projectName}.csproj"), sb.ToString());
}

static void WriteClass(string projectDir, string projectName, int classIndex, int methodsPerClass, string? previousProject, bool isFirstClassOfProject)
{
    var className = $"Class{classIndex:D3}";
    var sb = new StringBuilder();
    sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"namespace {projectName};");
    sb.AppendLine();
    sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"public sealed class {className}");
    sb.AppendLine("{");

    for (var methodIndex = 0; methodIndex < methodsPerClass; methodIndex++)
    {
        var isLastMethod = methodIndex == methodsPerClass - 1;
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"    public int Method{methodIndex:D2}(int input)");
        sb.AppendLine("    {");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"        var value = input + {methodIndex};");
        sb.AppendLine("        if (value % 2 == 0)");
        sb.AppendLine("        {");
        sb.AppendLine("            value += 1;");
        sb.AppendLine("        }");

        if (!isLastMethod)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"        value += Method{methodIndex + 1:D2}(value);");
        }
        else if (previousProject is not null && isFirstClassOfProject)
        {
            // Cross-project edge: last method of the first class calls into the previous project.
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"        value += new {previousProject}.Class000().Method00(value);");
        }

        sb.AppendLine("        return value;");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    sb.AppendLine("}");

    File.WriteAllText(Path.Combine(projectDir, $"{className}.cs"), sb.ToString());
}

static void WriteProgram(string projectDir, string projectName)
{
    File.WriteAllText(
        Path.Combine(projectDir, "Program.cs"),
        $"var result = new {projectName}.Class000().Method00(1);{Environment.NewLine}Console.WriteLine(result);{Environment.NewLine}");
}

static void WriteSolution(string outputDir, List<string> projectNames)
{
    var sb = new StringBuilder();
    sb.AppendLine();
    sb.AppendLine("Microsoft Visual Studio Solution File, Format Version 12.00");
    sb.AppendLine("# Visual Studio Version 17");

    var guids = projectNames.ToDictionary(p => p, _ => Guid.NewGuid().ToString("B", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant());

    foreach (var project in projectNames)
    {
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture,
            $"Project(\"{{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}}\") = \"{project}\", \"{project}\\{project}.csproj\", \"{guids[project]}\"");
        sb.AppendLine("EndProject");
    }

    sb.AppendLine("Global");
    sb.AppendLine("\tGlobalSection(SolutionConfigurationPlatforms) = preSolution");
    sb.AppendLine("\t\tDebug|Any CPU = Debug|Any CPU");
    sb.AppendLine("\tEndGlobalSection");
    sb.AppendLine("\tGlobalSection(ProjectConfigurationPlatforms) = postSolution");
    foreach (var project in projectNames)
    {
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"\t\t{guids[project]}.Debug|Any CPU.ActiveCfg = Debug|Any CPU");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"\t\t{guids[project]}.Debug|Any CPU.Build.0 = Debug|Any CPU");
    }

    sb.AppendLine("\tEndGlobalSection");
    sb.AppendLine("EndGlobal");

    File.WriteAllText(Path.Combine(outputDir, "Synth.sln"), sb.ToString());
}
