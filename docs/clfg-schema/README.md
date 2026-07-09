# CLFG v1 — JSON Schema and annotated example

Full contract: `skills/debtlens-clfg-format/SKILL.md`. This directory publishes the machine-checkable
half of that contract.

- `manifest.schema.json`, `node.schema.json`, `edge.schema.json`, `branch.schema.json`,
  `entrypoint.schema.json`, `package.schema.json` — one schema per artifact inside `clfg.zip`.
  `nodes-NNN.json`/`edges-NNN.json` shards validate as a JSON array of `node.schema.json` /
  `edge.schema.json` items respectively; `branches.json`/`entrypoints.json`/`packages.json` are
  arrays of their own schema.
- `example/` — a real (small, hand-built) CLFG report, unzipped and pretty-printed for reading.
  Regenerated together with `tests/golden/basic-web-api.clfg.zip` by `tools/update-golden.sh` — see
  that script and `tools/UpdateGolden/Program.cs` for why the sample graph is hand-built rather than
  a live `analyze` run (SymbolWalker/OperationWalker land in plan stage 3).
- `CHANGELOG.md` — schema-version history (skill §8).

Validated by `DebtLens.Analysis.Tests.Clfg.SchemaValidationTests` (writer output vs these schemas)
and `GoldenComparisonTests` (checked-in golden reproduces byte-for-byte, skill §10/§11).
