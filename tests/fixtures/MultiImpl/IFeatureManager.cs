namespace MultiImpl;

// Stands in for Microsoft.FeatureManagement.IFeatureManager (not referenced by this fixture) -
// FeatureFlagScanner only needs the method name (IsEnabledAsync) + a string-literal argument, not the
// real package (same technique as FakeScrutorDecorate.cs / FakeMediatR.cs).
public interface IFeatureManager
{
    Task<bool> IsEnabledAsync(string feature);
}
