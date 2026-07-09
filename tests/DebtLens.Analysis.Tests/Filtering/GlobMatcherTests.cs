using DebtLens.Analysis.Filtering;
using Xunit;

namespace DebtLens.Analysis.Tests.Filtering;

public class GlobMatcherTests
{
    [Theory]
    [InlineData("Shop.Core/Migrations/Init.cs", "**/Migrations/**", true)]
    [InlineData("Shop.Core/Order.cs", "**/Migrations/**", false)]
    [InlineData("Shop.Api/Controllers/OrdersController.cs", "**/Controllers/**", true)]
    [InlineData("Shop.Api/Program.cs", "Shop.Api/*.cs", true)]
    [InlineData("Shop.Api/Sub/Program.cs", "Shop.Api/*.cs", false)]
    public void Matches_glob_patterns_against_solution_relative_paths(string path, string glob, bool expected)
    {
        Assert.Equal(expected, GlobMatcher.IsMatch(path, [glob]));
    }

    [Fact]
    public void No_globs_never_matches()
    {
        Assert.False(GlobMatcher.IsMatch("anything.cs", []));
    }

    [Fact]
    public void Any_of_multiple_globs_matching_is_enough()
    {
        Assert.True(GlobMatcher.IsMatch("Shop.Core/Migrations/Init.cs", ["**/Generated/**", "**/Migrations/**"]));
    }
}
