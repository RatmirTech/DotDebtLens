using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>Stage 0 DoD: exit codes and --help contract are locked down before any analysis logic exists.</summary>
public class CliExitCodeTests
{
    [Fact]
    public async Task No_arguments_returns_invalid_arguments_exit_code()
    {
        var exitCode = await RunAsync();

        Assert.Equal(2, exitCode);
    }

    [Theory]
    [InlineData("analyze")]
    [InlineData("dead-code")]
    [InlineData("obsolete-report")]
    [InlineData("flow")]
    public async Task Root_help_lists_all_four_commands(string commandName)
    {
        var (exitCode, output) = await RunCapturingAsync("--help");

        Assert.Equal(0, exitCode);
        Assert.Contains(commandName, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Analyze_without_required_argument_returns_invalid_arguments_exit_code()
    {
        var exitCode = await RunAsync("analyze");

        Assert.Equal(2, exitCode);
    }

    [Fact]
    public async Task Flow_without_required_entry_option_returns_invalid_arguments_exit_code()
    {
        var exitCode = await RunAsync("flow", "--input", ".");

        Assert.Equal(2, exitCode);
    }

    private static Task<int> RunAsync(params string[] args) => global::DebtLens.Cli.Program.Main(args);

    private static async Task<(int ExitCode, string Output)> RunCapturingAsync(params string[] args)
    {
        var originalOut = Console.Out;
        using var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            var exitCode = await global::DebtLens.Cli.Program.Main(args);
            return (exitCode, writer.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }
}
