# CLFG format CHANGELOG

Every entry here corresponds to a schema-affecting PR under the procedure in
skills/debtlens-clfg-format/SKILL.md §8: schema PR → golden regeneration (`tools/update-golden.sh`)
→ `format-change` issue for the UI repo → green contract tests on both sides.

## (no bump) - ROADMAP-post-mvp.md train 0.5 ("Оценка и калибровка")

CLFG stays at **1.3.0** - this train deliberately does NOT touch the graph format. Work
profiles/rates/estimates/calibration reports are a separate artifact domain (their own JSON files:
`.debtlens/profiles/*.json`, `rates.json`, changeset.json's own consumer side) that CONSUME a
change-set derived from the graph (obsolete-cascade's changeset.json, or a plain manual counts file)
- they don't attach new facts to nodes/edges the way Evidence (1.3) or FeatureFlags (1.3) do, so
there's no natural graph-schema home for them and no reason to force one. See docs/limitations.md.

New CLI: `estimate --profile --scope --rates [--capacity] [--seed]` (Monte Carlo Beta-PERT
simulation over a change-set's category counts - P50/P80 hours, never a point number), `rates set`/
`rates list` (three-point hourly rates per work category), `calibrate <actuals.csv>` (re-derives
rates from closed-task actuals, publishes MMRE + P80 coverage), `interest --node` (churn-proxy +
optional weekly-survey hours/week of ongoing friction, payback-in-weeks against a given principal).

## 1.3.0 - ROADMAP-post-mvp.md train 0.4 ("Evidence и фича-флаги")

Additive-only minor bump.

- **`Node.evidence[]`**: a list of facts about the node, each tagged with provenance
  (`static`/`manual`/`runtime`/`spike`). `analyze` itself leaves this empty in this build (no
  "static" evidence is auto-populated - dead-code confidence/keep-tags already cover that ground via
  SARIF/tags, duplicating it as Evidence would just be noise); `import-usage` appends `runtime`
  evidence, `merge-annotations` appends `manual` evidence. Nothing is ever removed automatically.
- **New file `feature-flags.json`**: one entry per distinct flag name found gated by an
  `IsEnabled`/`IsEnabledAsync` call anywhere in the solution, cross-referenced against every
  `appsettings*.json` file's `FeatureManagement`/`Features` section. Verdict is `undefined` (no
  appsettings file mentions it), `constant` (every environment that defines it agrees), or
  `active-toggle` (at least two disagree) - deliberately not the roadmap's fuller
  dead-by-flag/stale vocabulary, which needs usage/time evidence this build doesn't compute here
  (see docs/limitations.md). Also surfaced in findings.sarif as **DL0007 StaleFeatureFlag** for
  `constant`-verdict flags.
- **findings.sarif DL0006 StaleEndpoint**: a conjunction of three independent signals - statically
  isolated (zero incoming edges) AND zero recent runtime traffic AND manually confirmed
  stale-candidate. Any one or two alone is deliberately not enough.
- **New CLI**: `import-usage <usage-file>` (RPS export → runtime evidence on matching HTTP
  entrypoints), `merge-annotations <annotations-file>` (manual labels/notes → manual evidence),
  `stale` (re-evaluates DL0006 on demand against whatever evidence a report currently carries),
  `feature-flags`. `import-usage`/`merge-annotations` are the first commands that rewrite an
  existing clfg.zip in place (or to `--output`) - unlike `apply`'s deliberate dry-run-only source
  file boundary, clfg.zip is DebtLens's own artifact, so enriching it in place carries none of that
  risk.

## 1.2.0 - ROADMAP-post-mvp.md train 0.3 ("Мутации и CI")

Additive-only minor bump.

- **`NodeMetrics.churn{30,90,365}`**: git commit-count over trailing windows, file-level. Only
  populated when `analyze --churn` is passed - off by default, since (unlike everything else in
  CLFG) it depends on when you run analyze and how deep your checkout is, not just on source
  content; turning it on by default would break "same source -> byte-identical clfg.zip" (skill §9)
  for every report. See docs/limitations.md.
- **New file `satd.json`** (`satd.schema.json`): self-admitted technical debt comments
  (TODO/FIXME/HACK/XXX/временно by default, `analyze --satd-patterns` overrides), bound to their
  nearest enclosing member. Also surfaced in findings.sarif as **DL0005 Satd**.
- **findings.sarif DL0004 CyclicDependency**: one result per type/project-level `Component` from
  components.json (1.1.0) - method-level cycles are informational data only, not a finding (skill
  invariant carried over from 0.2: recursion is normal control flow, not debt).
- **New edge tags `mediator:send` / `mediator:publish`**: MediatR `Send`/`Publish` dispatch,
  certainty `rta` (a real handler implementation was found via `SymbolFinder`, not a DI registration
  match - see docs/limitations.md for the generic-`IRequest<TResponse>`-only scope cut).
- **New CLI**: `obsolete-cascade --root --reason` (writes changeset.json; --dry-run is the only mode
  in this build - see docs/limitations.md), `apply changeset.json` (preview only, same reason),
  `ai-report --changeset`, `gate --policy` (thresholds + ratchet baseline; policy file is JSON, not
  the roadmap's `policy.yml` - see docs/limitations.md), `satd`.

## 1.1.0 - ROADMAP-post-mvp.md train 0.2 ("Достоверность и пакеты")

Additive-only minor bump; every 1.0 reader keeps working unmodified (skill §8).

- **`packages.json` is now populated.** PackageUsageMapper resolves each project's restored
  `obj/project.assets.json`, matches referenced assemblies to the symbols OperationWalker actually
  touches, and emits real `usesPackage` edges + `id/version/transitive/projects/usageCount` package
  records. A package with `usageCount: 0` is a real, restored dependency nothing in the code calls -
  exactly the "is this safe to drop?" signal `package-impact` is built on.
- **`Node.assembly`** (nullable string): the compiled assembly name. Mitigates (does not fully close -
  that's format 2.0) doc-comment ID collisions between same-named symbols in different projects;
  `DLW011 AmbiguousDocId` warns once per report when a collision is detected.
- **`Edge.certainty`**: `exact | di-resolved | rta | cha | any`, populated only on interface/abstract
  dispatch edges. `rta` (reachable-type analysis: the implementation's type is observed instantiated
  somewhere) replaces part of what used to be a single flat `dispatch:any` tag; `cha` is the remaining,
  less-certain class-hierarchy fallback. Reachability's dead-code confidence now only lets `cha`/`any`
  incoming edges NOT protect a node from High confidence (skill invariant: only exact/di-resolved/rta
  count as real evidence of use).
- **`ViaDi.chain`**: populated for a Scrutor-shaped `.Decorate<TI,TDecorator>()` registration - the
  wrapped registration(s) this edge's target decorates. Restricted to interfaces with exactly one
  prior registration (see docs/limitations.md).
- **New DI resolution**: keyed registrations (`AddKeyed*<TI,TImpl>(key)` → `ViaDi.lifetime =
  "Keyed:{key}"`), the closed (non-open-generic) `typeof(...)` two-argument registration overload,
  `IOptions<T>`/`IOptionsSnapshot<T>`/`IOptionsMonitor<T>` parameters (→ `keptBy:config` tag), and
  `GetService<T>`/`GetRequiredService<T>` service-locator calls (→ a `references` edge tagged
  `service-locator`, certainty `any`).
- **New file `components.json`** (`component.schema.json`): strongly-connected components of the
  `calls` subgraph at method/type/project granularity (Tarjan's algorithm), 2+ members only.
- **New CLI**: `package-impact --package <Id>`, `exclusive --roots e1,e2,...`, `diff old.clfg new.clfg`.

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
