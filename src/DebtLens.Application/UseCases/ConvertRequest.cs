namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md train 1.0: `debtlens convert old.clfg.zip new.clfg.zip` (CLFG 1.x -> 2.0 ID migration).</summary>
public sealed record ConvertRequest(string OldInputPath, string NewOutputPath);
