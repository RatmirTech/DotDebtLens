# ROADMAP.md — дорожная карта DebtLens

Сводит воедино все планы и решения проекта. Детальные планы MVP — в `plans/`; обоснование
направлений — в `docs/debtlens-vision-article.md`.

**Позиционирование:** измеритель стоимости изменений .NET-систем. Долг — первый режим,
конечная форма — Change-Impact Engine (долг, миграции, оценка задач, CI-гейты, контекст для
LLM-агентов на одном графе).

---

## Фаза 1 — MVP (текущая) · цель: v0.1.0

Read-only анализ + визуализация. Границы долга зафиксированы в `docs/mvp-debt-scope.md`.

### CLI (`plans/cli-development-plan.md`)
| Этап | Содержание | Выход |
|---|---|---|
| 0 | Скелет: solution, слои, System.CommandLine, CI, ADR, архитектурный тест | каркас |
| 1 | MSBuildWorkspace, multi-targeting, degraded-режим (exit 3) | загрузка любых .sln |
| 2 | **Контракт:** модель, CLFG writer/reader, JSON Schema, golden-инфра, детерминизм | старт UI-команды |
| 3 | SymbolWalker + OperationWalker + метрики; `obsolete-report` | первая ценность |
| 4 | DiResolver, dispatch, BranchExtractor; `flow` (mermaid/json) | цепочки выполнения |
| 5 | Entrypoints, достижимость, keep-эвристики, confidence; `dead-code` + SARIF | главная аналитика |
| 6 | Кэш/инкрементальность, перф-бюджеты, polish, публикация dotnet tool | релиз 0.1.0 |

### UI (`plans/angular-development-plan.md`, старт после CLI-этапа 2)
| Этап | Содержание |
|---|---|
| 0 | Каркас, codegen типов из схемы, contract-тесты на golden |
| 1 | Load + Web Worker (распаковка, индексы, все обходы), обработка ошибок |
| 2 | Dashboard (агрегаты, переходы с фильтрами) |
| 3 | Flow Explorer v1: Cytoscape+ELK, раскрытие, инспектор, URL-state |
| 4 | Flow Explorer v2: viaDi, ветвления, фильтры, path finder, compound |
| 5 | Dead Code + Obsolete (virtual scroll, SARIF-join, экспорт) |
| 6 | Перф, a11y, темы, полный e2e, релиз 0.1.0 (синхронно с CLI) |

**Гейт фазы:** все AC обеих спецификаций зелёные; schemaVersion 1.0 заморожена; quickstart с
чистой машины ≤ 10 минут.

---

## Фаза 2 — Мутации и CI · цель: v0.2.x

1. **`obsolete-cascade`** — каскадная пометка `[Obsolete]`: эксклюзивное множество (тесты —
   потребители), changeset + `--dry-run`.
2. **`apply`** — применение changeset через Roslyn (идемпотентно, ревьюемо).
3. **ai-report** (json+md) — контекст изменений для внешнего агента; заготовка Jira-спецификаций.
4. **`package-impact`** — footprint пакета (CAE-метрика), послойный план удаления, диаграммы в UI.
5. **`diff`** двух отчётов — дельты метрик, основа трендов.
6. **`gate` + `.debtlens/policy.yml`** — пороги метрик в CI: max, ratchet («только не хуже»),
   grace-периоды запрещённых пакетов; вывод junit/sarif/markdown/webhook.
7. **Git-история** → ChangeFreq (процентная ставка долга, hotspot-приоритизация); PRI = INT/REE.
8. **SATD-детектор** (TODO/FIXME/HACK) в каталог правил.
9. **Feature-flag анализ** (`docs/di-and-feature-flag-analysis.md` часть B): матрица
   «флаг × окружение», вердикты dead-by-flag / stale / orphan / undefined, client-endpoint флаги.
10. **MediatR-линкер** — первый плагин диспетчеризации (доказывает плагинную архитектуру).
11. Расширения DI: decorator chains (Scrutor), keyed, открытые генерики, IOptions (часть A там же).

**Гейт фазы:** каскад на реальном проекте без ложных пометок high-confidence; gate работает в
GitHub Actions/GitLab CI; TDR-совместимый вывод для внешней отчётности.

---

## Фаза 3 — Платформа и экономика · цель: v0.3.x

1. **Backend API** (ASP.NET Core): хранение истории отчётов, тренды TDI/Backlog; UI работает в
   обоих режимах (файл/сервер).
2. **Метрики полностью** (`docs/tech-debt-metrics.md`): BR/CAE/REE/CR/EXP/PRI, дашборд аналитика.
3. **Калибровка**: импорт факт-часов (Jira), расчёт k_low/k_high, оценки диапазоном.
4. **Migration mode**: профили cost-функций; первый — `document-to-relational`
   (MongoDB → PostgreSQL, 6 слоёв, спец-обработка «только-в-тестах»).
5. **Estimation mode**: разметка области задачи в UI → change-set, REE, риск, шаблон спецификации.
6. **Jira-интеграция**: создание задач из находок со спецификацией из ai-report.
7. **Запрещённые библиотеки** как управляемые списки (внешний источник + policy).
8. Каталог правил расширенно: N+1 EF Core, секреты, God-классы, sync-over-async и т.д. — плагины
   `IDebtRule`.

**Гейт фазы:** аналитик получает цифры «очки → часы-диапазон → деньги» с кликом до символов;
одна реальная миграция оценена и сверена с фактом.

---

## Фаза 4 — Экосистема и агенты · цель: v1.0

1. **MCP-сервер `debtlens-mcp`**: get_change_set / get_flow / get_consumers /
   get_migration_plan / get_context_pack / verify_change_set — контекст и верификация для
   LLM-агентов (Claude Code и др.).
2. **SDK правил и профилей**: сторонние правила и миграционные профили NuGet-пакетами.
3. Экспортёры: Neo4j/Cypher, GraphML, Mermaid.
4. Cecil-бэкенд (анализ без исходников) — по спросу.
5. Подпись changeset'ов для автоматического применения в CI.

**Гейт фазы:** внешний агент через MCP выполняет задачу по context pack и проходит
verify_change_set без ручной сверки.

---

## Постоянные треки (все фазы)

- **Dogfooding**: каждый релиз анализирует сам себя; собственный policy.yml с ratchet.
- **Производительность**: nightly-бюджеты (CLI: 50 проектов ≤ 5 мин; UI: 1М рёбер ≤ 15 сек) —
  регрессия = блокер.
- **Формат**: semver-дисциплина, golden-файлы, contract-тесты обеих сторон.
- **Честность**: каждая эвристика документируется в limitations; уверенность всегда явная.

## Осознанно вне скоупа (пока)

VB.NET / F#; runtime-профилирование; анализ фронтенд-кода клиентов; конкуренция с PVS/Sonar по
числу пофайловых правил; автоматические правки без ревью человека.
