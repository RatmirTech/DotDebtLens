namespace ObsoleteZoo;

public class OrderCalculator
{
    [Obsolete("Use ModernGadget instead")]
    public decimal CalculateLegacyDiscount(decimal total) => total * 0.9m;

    [Obsolete("Removed in v3; will throw at runtime", true)]
    public decimal CalculateDangerousDiscount(decimal total) => total * 0.5m;

    [Obsolete]
    public decimal LegacyTaxRate { get; set; }

    public decimal CalculateTotal(decimal total) => total;
}
