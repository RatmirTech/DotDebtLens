namespace DebtLens.Application.UseCases;

/// <summary>Shared by every use-case reading `--input &lt;dir|file.clfg&gt;` (mvp-cli.md §2.3).</summary>
internal static class ClfgInputResolver
{
    public static string? ResolveClfgPath(string inputPath)
    {
        if (File.Exists(inputPath))
        {
            return inputPath;
        }

        var candidate = Path.Combine(inputPath, "clfg.zip");
        return File.Exists(candidate) ? candidate : null;
    }
}
