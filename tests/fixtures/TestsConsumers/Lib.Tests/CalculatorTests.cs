using Xunit;

namespace Lib.Tests;

public class CalculatorTests
{
    [Fact]
    public void Doubles()
    {
        Assert.Equal(4, Calculator.OnlyCalledFromTests(2));
    }
}
