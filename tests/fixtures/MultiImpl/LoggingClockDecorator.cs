namespace MultiImpl;

// Wraps whatever IClock was registered (SystemClock, via the typeof(...) form in Program.cs) -
// registered with a Scrutor-shaped `services.Decorate<IClock, LoggingClockDecorator>()` call.
public sealed class LoggingClockDecorator(IClock inner) : IClock
{
    public DateTimeOffset GetUtcNow()
    {
        Console.WriteLine("clock read");
        return inner.GetUtcNow();
    }
}
