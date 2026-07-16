namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.2 item 6: `diff old.clfg new.clfg`. Each path follows the same `--input` resolution rule as every other command (a clfg.zip file, or a directory containing one).</summary>
public sealed record DiffRequest(string OldInputPath, string NewInputPath);
