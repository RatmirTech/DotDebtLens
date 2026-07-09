namespace ObsoleteZoo;

/// <summary>The only remaining consumer of the "Use ModernGadget instead" obsolete members.</summary>
public class CheckoutFlow
{
    private readonly OrderCalculator _calculator = new();
    private readonly LegacyWidget _widget = new();

    public decimal ApplyDiscount(decimal total) => _calculator.CalculateLegacyDiscount(total);

    public void Prepare() => _widget.DoWork();
}
