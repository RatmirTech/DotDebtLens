using System.Runtime.CompilerServices;
using Xunit;

// These tests call Program.Main in-process and share process-global state (Console.Out redirection,
// MSBuildLocator's one-time registration) - running test classes concurrently corrupts results.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

internal static class AssemblyModuleInitializer
{
    /// <summary>
    /// Spectre.Console's AnsiConsole.Console is a process-wide singleton that captures a reference to
    /// Console.Out the first time it's accessed, in whichever test happens to run first - not a live
    /// pass-through. CliExitCodeTests.RunCapturingAsync temporarily swaps Console.Out via
    /// Console.SetOut; if that test runs before anything else has touched AnsiConsole.Console
    /// (Program.Main does, on every invocation, via services.AddSingleton(AnsiConsole.Console)), the
    /// singleton permanently latches onto that test's disposed StringWriter. Every later call to
    /// AnalyzeCommand's console.MarkupLineInterpolated(...) then throws ObjectDisposedException, which
    /// System.CommandLine's default exception handler swallows into a bare exit code 1 - this was the
    /// root cause of AnalyzeDegradedTests intermittently seeing exit 1 instead of 3, depending on test
    /// execution order. Forcing the singleton to initialize here, before any test can run, pins it to
    /// the real, stable Console.Out for the whole test process.
    /// </summary>
    [ModuleInitializer]
    public static void WarmUpAnsiConsoleSingleton()
    {
        _ = Spectre.Console.AnsiConsole.Console;
    }
}
