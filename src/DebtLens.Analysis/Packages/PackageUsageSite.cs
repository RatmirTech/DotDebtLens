using CoreLocation = DebtLens.Core.Graph.Location;

namespace DebtLens.Analysis.Packages;

/// <summary>
/// One reference from a walked node to a symbol whose containing assembly is external (metadata-only,
/// i.e. not compiled from this solution's own source) - raw material for <see cref="PackageUsageMapper"/>
/// to resolve into packages.json/usesPackage edges once it knows which NuGet package that assembly
/// came from (ROADMAP-post-mvp.md 0.2 item 1). Collected by OperationWalker at the same call sites that
/// already resolve the target symbol, so no separate walk is needed.
/// </summary>
public sealed record PackageUsageSite(string FromNodeId, string AssemblyName, CoreLocation Site);
