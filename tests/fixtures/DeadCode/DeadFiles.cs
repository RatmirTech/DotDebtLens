namespace DeadCode;

public static class LiveEntry
{
    public static string Describe() => "alive";

    // Genuinely dead: private, zero incoming edges, zero keep-tags -> confidence high.
    private static void DeadPrivateMethod()
    {
    }
}

// Genuinely dead: internal, never referenced anywhere -> confidence high.
internal sealed class DeadInternalHelper
{
    public void Do()
    {
    }
}
