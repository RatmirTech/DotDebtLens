# CLFG format CHANGELOG

Every entry here corresponds to a schema-affecting PR under the procedure in
skills/debtlens-clfg-format/SKILL.md §8: schema PR → golden regeneration (`tools/update-golden.sh`)
→ `format-change` issue for the UI repo → green contract tests on both sides.

## 1.0.0 - plan stage 2 (contract stage)

Initial CLFG v1 contract. Container: `manifest.json`, sharded `nodes-NNN.json`/`edges-NNN.json`
(50 000 records/shard), `branches.json`, `entrypoints.json`, `packages.json` inside `clfg.zip`.
Closed kind lists: Node (`project|namespace|type|method|property|field|endpoint|package`), Edge
(`calls|reads|writes|references|implements|inherits|overrides|injects|registers|tests|usesPackage|configures`),
Branch (`if|switch|ternary|pattern|try`), Entrypoint (`http|main|hosted|test|public-api`).

Not yet exercised by a real `analyze` run - the writer/reader/schema/determinism/golden
infrastructure is proven against a hand-built sample graph (`tools/UpdateGolden`) mirroring this
skill's own worked example, because SymbolWalker/OperationWalker land in plan stage 3. The golden
set expands to fixture-derived graphs (`BasicWebApi`, `ObsoleteZoo`, ...) starting then.
