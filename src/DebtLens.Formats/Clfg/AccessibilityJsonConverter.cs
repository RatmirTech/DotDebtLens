using System.Text.Json;
using System.Text.Json.Serialization;
using DebtLens.Core.Graph;

namespace DebtLens.Formats.Clfg;

/// <summary>Exact wire values from skill §3: "public"|"internal"|"protected"|"private".</summary>
public sealed class AccessibilityJsonConverter : JsonConverter<Accessibility>
{
    public override Accessibility Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString() switch
        {
            "public" => Accessibility.Public,
            "internal" => Accessibility.Internal,
            "protected" => Accessibility.Protected,
            "private" => Accessibility.Private,
            var other => throw new JsonException($"Unknown accessibility value: {other}"),
        };

    public override void Write(Utf8JsonWriter writer, Accessibility value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Protected => "protected",
            Accessibility.Private => "private",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        });
}
