namespace MultiImpl;

public sealed class CheckoutFeature(IFeatureManager featureManager)
{
    // "NewCheckout": false in appsettings.json, true in appsettings.Production.json -> active-toggle.
    public Task<bool> IsNewCheckoutEnabled() => featureManager.IsEnabledAsync("NewCheckout");

    // "LegacyExport": true everywhere it's defined -> constant.
    public Task<bool> IsLegacyExportEnabled() => featureManager.IsEnabledAsync("LegacyExport");

    // Never defined in any appsettings*.json -> undefined.
    public Task<bool> IsGhostFlagEnabled() => featureManager.IsEnabledAsync("GhostFlag");
}
