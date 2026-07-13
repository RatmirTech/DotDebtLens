namespace MultiImpl;

// Registered via `services.AddKeyedSingleton<ICache, MemoryCache>("mem")` - DiRegistration.Lifetime becomes "Keyed:mem".
public sealed class MemoryCache : ICache
{
    public string? Get(string key) => null;
}
