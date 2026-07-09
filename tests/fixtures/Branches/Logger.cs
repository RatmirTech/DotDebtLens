namespace Branches;

public sealed class Logger
{
    public void LogTrue() => Console.WriteLine("true branch");

    public void LogFalse() => Console.WriteLine("false branch");

    public void LogCaseZero() => Console.WriteLine("case 0");

    public void LogCaseOne() => Console.WriteLine("case 1");

    public void LogDefault() => Console.WriteLine("default case");
}
