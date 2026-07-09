using CoreLocation = DebtLens.Core.Graph.Location;

namespace DebtLens.Analysis.Di;

/// <summary>One resolved `Add{Scoped,Singleton,Transient}&lt;TI,TImpl&gt;()`-style registration, keyed by interface method ID in <see cref="DiRegistrationTable"/>.</summary>
public sealed record DiRegistration(
    string ImplementationMethodId,
    string Registration,
    CoreLocation? Site,
    string Lifetime,
    bool Conditional,
    string? Condition);
