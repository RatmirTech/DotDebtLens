namespace Broken;

public class Widget
{
    // Deliberate compile error (CS0246: undefined type) so this project lands in the degraded set.
    public UndefinedType Build() => new UndefinedType();
}
