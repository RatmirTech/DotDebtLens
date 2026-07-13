# CLFG format CHANGELOG

Every entry here corresponds to a schema-affecting PR under the procedure in
skills/debtlens-clfg-format/SKILL.md §8: schema PR → golden regeneration (`tools/update-golden.sh`)
→ `format-change` issue for the UI repo → green contract tests on both sides.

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
