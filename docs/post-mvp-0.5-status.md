# Post-MVP CLI status: trains 0.2 → 0.5

Статус на конец train 0.5 (см. `ROADMAP-post-mvp.md`). Покрывает только CLI-сторону (как и было
запрошено); UI-поезда из роадмапа не затронуты. Каждый поезд закрыт отдельным коммитом
(`stage 0.2` … `stage 0.5`), с полным build+test+dogfooding-циклом и ревью diff'а golden-файлов
перед коммитом — тот же процесс, что и в MVP (stage 0-6).

## Train 0.2 — «Достоверность и пакеты» (CLFG 1.1.0)

| Пункт роадмапа | Статус | Где |
|---|---|---|
| PackageUsageMapper, `packages.json` | ✅ | `PackageUsageMapper`, `PackageAssetsReader` |
| `package-impact --package` | ✅ (footprint по 2 категориям вместо 4, план удаления полностью через Kahn's algorithm на type-level графе) | `PackageImpactUseCase` |
| Certainty на dispatch-рёбрах (exact/di-resolved/rta/cha/any) | ✅ | `InterfaceDispatchLinker`, `EdgeCertainty` |
| SCC-конденсация, `components.json`, DL0004 | ✅ | `SccComputer`, `TarjanScc` |
| `exclusive --roots` | ✅ (плоский BFS, не через конденсацию — см. ограничения) | `ReachabilityEngine.ComputeExclusive` |
| `diff old.clfg new.clfg` | ✅ | `DiffUseCase` |
| DI-расширения (keyed, typeof closed-form, Scrutor single-alt, IOptions, GetService) | ✅ (открытые generics и multi-alt декораторы — нет) | `DiResolver`, `InterfaceDispatchLinker` |
| Поле `assembly`, DLW011 | ✅ | `Node.Assembly` |

## Train 0.3 — «Мутации и CI» (CLFG 1.2.0)

| Пункт роадмапа | Статус | Где |
|---|---|---|
| `obsolete-cascade --root --reason` | ✅ (только dry-run — решение пользователя в сессии) | `ObsoleteCascadeUseCase` |
| `apply changeset.json` | ✅ (только dry-run — не пишет в .cs) | `ApplyUseCase` |
| `ai-report` | ✅ | `AiReportUseCase` |
| `gate --policy` | ✅ (JSON, не YAML; без webhook) | `GateUseCase` |
| SATD-детектор, DL0005 | ✅ (простой substring-матчинг) | `SatdScanner` |
| Git-churn → `metrics.churn{30,90,365}` | ✅ (opt-in `--churn`, файл-уровень) | `GitChurnScanner` |
| MediatR-линкер | ✅ (только generic `IRequest<TResponse>`, без behaviors) | `MediatRLinker` |

## Train 0.4 — «Evidence и фича-флаги» (CLFG 1.3.0)

| Пункт роадмапа | Статус | Где |
|---|---|---|
| Evidence-слой (`Node.evidence[]`) | ✅ (provenance static не проставляется автоматически) | `Evidence`, `EvidenceProvenance` |
| `import-usage` | ✅ (файл-экспорт, без живого коннектора) | `ImportUsageUseCase` |
| `merge-annotations` | ✅ | `MergeAnnotationsUseCase` |
| Staleness-вердикты, DL0006 | ✅ (конъюнкция из 3 сигналов) | `StalenessEngine` |
| Feature-flags, `feature-flags.json`, DL0007 | ✅ (verdict: undefined/constant/active-toggle; без dead-by-flag/stale и без branch-уровня) | `FeatureFlagScanner` |

## Train 0.5 — «Оценка и калибровка» (без бампа CLFG — отдельный домен артефактов)

| Пункт роадмапа | Статус | Где |
|---|---|---|
| Профили работ | ✅ (`default` + `document-to-relational`, JSON вместо YAML) | `WorkProfile`, `BuiltInWorkProfiles` |
| `estimate` (Monte Carlo) | ✅ Beta-PERT симуляция, только P50/P80, никогда точечных чисел | `MonteCarloEngine`, `EstimateUseCase` |
| `rates` | ✅ | `RatesUseCase` |
| `calibrate` | ✅ (P80-покрытие сверяется с записанной в CSV оценкой, не с живой пересимуляцией) | `CalibrateUseCase` |
| Migration-профиль `document-to-relational` | ✅ как декларативный профиль; n_c — только вручную (нет сканера Mongo-схем) | `BuiltInWorkProfiles.DocumentToRelational` |
| Интерес долга I(d) | ✅ churn-прокси + опциональный weekly-survey CSV | `InterestUseCase` |

## Итоговые цифры

- Тесты: 33 (Analysis) + 69 (Integration) + 11 (Architecture) = **113**, все зелёные на конец 0.5.
- Golden-файлы регенерированы и вручную сверены (diff-ревью) на каждом поезде, затрагивавшем CLFG (0.2/0.3/0.4); 0.5 CLFG не трогает.
- Полный, честный список упрощений/ограничений — `docs/limitations.md` (растёт вместе с каждым поездом, как и в MVP).
- Полная история схемы — `docs/clfg-schema/CHANGELOG.md` (1.0.0 → 1.3.0).

## Реальные баги, найденные догфудингом (не юнит-тестами) и исправленные по ходу

Каждый — до коммита соответствующего поезда, не после:

1. **Train 0.2**: `SccComputer` падал на коллизии ID top-level `Main` (уже известная, задокументированная проблема из MVP) — не было defensive `GroupBy+First` перед `ToDictionary`.
2. **Train 0.2**: три краша Spectre.Console markup на литеральных `[`/`]` в интерполированном выводе (`package-impact`, `exclusive`, заголовок колонки таблицы) — узлы с `[]` в сигнатуре массива и декоративные скобки не экранировались.
3. **Train 0.3**: `MediatRLinker` не находил НИ ОДНОГО dispatch — проверка receiver-типа копировала паттерн для extension-методов, а `Send`/`Publish` в MediatR — обычные instance-методы интерфейса.
4. **Train 0.4**: `FeatureFlagScanner.DeriveEnvironment` падал на точном `"appsettings.json"` (без суффикса окружения) — off-by-one, т.к. prefix `"appsettings."` и suffix `".json"` оба претендовали на одну и ту же точку.
5. **Train 0.4**: `StaleUseCase` — тот же класс бага, что и в п.1 (top-level `Main` id collision), в НОВОМ месте; после этого — проактивный grep всего `src/` на все незащищённые `ToDictionary` по node/entrypoint id, подтвердивший, что больше нигде подобного нет.

Ни один из этих багов не был бы найден одними юнит-тестами на фикстурах — все найдены прогоном
реальных CLI-команд на собственном solution DebtLens (тот же принцип, что и в MVP: `.slnx`-баг,
minimal-API argument-index баг и property-accessor баг тоже были найдены только догфудингом).

## Что осознанно НЕ сделано (полный список — `docs/limitations.md`)

- `apply`/`obsolete-cascade` не пишут в `.cs`-файлы — только dry-run (явное решение пользователя).
- `gate --policy` — JSON, не YAML; нет webhook-вывода.
- MediatR: нет non-generic `IRequestHandler<T>`, нет `IPipelineBehavior<,>`.
- Feature-flags: нет полного словаря вердиктов (dead-by-flag/stale/orphan), нет branch-уровня.
- `estimate`/`interest` — упрощённая категоризация, нет автоматического n_c для migration-профиля.
- Гейты, требующие внешних данных (реальный пилотный проект, RPS из живого Grafana, реальные
  откалиброванные ставки), физически не могут быть формально закрыты без внешнего пилота — механизмы
  реализованы и додогфужены на фикстурах, но не подтверждены владельцами реального продакшн-проекта.
