using System.Text.Encodings.Web;
using System.Text.Json;

namespace DebtLens.Formats.Clfg;

/// <summary>
/// JsonSourceGenerationOptionsAttribute has no Encoder property, so ClfgJsonContext's default encoder
/// HTML-escapes "&lt;", "&gt;", "&amp;" - noisy in fields like viaDi.registration
/// ("AddScoped&amp;lt;IFoo, Foo&amp;gt;") and in golden-file diffs a human is supposed to review (skill §10).
/// This is a separate type from ClfgJsonContext on purpose: a static field initializer inside
/// ClfgJsonContext itself that reads ClfgJsonContext.Default races against the source generator's own
/// static initializer for Default within the same type's .cctor, and can observe it as null. Referencing
/// ClfgJsonContext.Default from a different type forces ClfgJsonContext to finish initializing first.
/// </summary>
internal static class ClfgSerializerOptions
{
    internal static readonly JsonSerializerOptions Relaxed =
        new(ClfgJsonContext.Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
