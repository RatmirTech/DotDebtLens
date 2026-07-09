using Xunit;

// These tests call Program.Main in-process and share process-global state (Console.Out redirection,
// MSBuildLocator's one-time registration) - running test classes concurrently corrupts results.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
