using System.Text.Json.Serialization;
using DebtLens.Core.Graph;

namespace DebtLens.Formats.Clfg;

/// <summary>
/// Source-gen context (skill §9 determinism: no indentation, camelCase, no reflection). Accessibility
/// gets AccessibilityJsonConverter here rather than a [JsonConverter] attribute on the Core record,
/// because that attribute would make DebtLens.Core reference a DebtLens.Formats type - Core must not
/// depend on anything of ours (AGENTS.md §5).
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = false,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    Converters = [typeof(AccessibilityJsonConverter)])]
[JsonSerializable(typeof(ClfgManifest))]
[JsonSerializable(typeof(List<Node>))]
[JsonSerializable(typeof(List<Edge>))]
[JsonSerializable(typeof(List<Branch>))]
[JsonSerializable(typeof(List<Entrypoint>))]
[JsonSerializable(typeof(List<PackageRef>))]
[JsonSerializable(typeof(List<Component>))]
[JsonSerializable(typeof(List<SatdFinding>))]
[JsonSerializable(typeof(List<FeatureFlag>))]
internal partial class ClfgJsonContext : JsonSerializerContext;
