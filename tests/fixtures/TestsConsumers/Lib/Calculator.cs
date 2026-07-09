namespace Lib;

public static class Calculator
{
    // internal (not public-api), called only from CalculatorTests -> reachableOnlyFromTests, not dead.
    internal static int OnlyCalledFromTests(int x) => x * 2;
}
