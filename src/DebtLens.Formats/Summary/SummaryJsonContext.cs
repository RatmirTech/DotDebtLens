using System.Text.Json.Serialization;
using DebtLens.Core.Summary;

namespace DebtLens.Formats.Summary;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AnalysisSummary))]
internal partial class SummaryJsonContext : JsonSerializerContext;
