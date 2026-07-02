using Xunit;

namespace DebtLens.Analysis.Tests;

/// <summary>Real walker unit tests land in plan stage 3 (SymbolWalker/OperationWalker on CSharpCompilation.Create snippets).</summary>
public class PlaceholderTests
{
    [Fact]
    public void Analysis_assembly_loads()
    {
        Assert.NotNull(typeof(global::DebtLens.Analysis.AssemblyMarker).Assembly);
    }
}
