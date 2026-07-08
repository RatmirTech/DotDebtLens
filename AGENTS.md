# AGENTS.md — инструкции для ИИ-агентов проекта DebtLens

Этот файл читает каждый агент перед любой задачей. Он общий для обоих приложений; секции 5 и 6 —
специфичные для backend (CLI) и frontend (UI). При разделении на два репозитория файл копируется
в оба, лишняя секция удаляется.

---

## 1. Что за проект

DebtLens — платформа анализа технического долга и стоимости изменений для .NET 8+ solution.
Два приложения, связанные ТОЛЬКО файловым контрактом:

- **`debtlens` (CLI, .NET 8)** — анализирует `.sln` через Roslyn, строит граф кода и пишет отчёт:
  `clfg.zip` (формат CLFG v1) + `findings.sarif` + `summary.json`.
- **`debtlens-ui` (Angular 18+)** — статический SPA, загружает отчёт локально (офлайн) и
  визуализирует: дашборд, Flow Explorer (цепочки выполнения), Dead Code, Obsolete.

Никаких общих библиотек между приложениями. Контракт — JSON Schema формата + golden-файлы.

## 2. Источники истины (порядок чтения перед задачей)

1. `AGENTS.md` (этот файл) — правила работы.
2. Скилл по своей зоне: `skills/debtlens-cli-development/` или `skills/debtlens-angular-ui/`.
3. Скилл `skills/debtlens-clfg-format/` — если задача читает/пишет отчёт (почти всегда).
4. План этапа: `plans/cli-development-plan.md` / `plans/angular-development-plan.md`.
5. Спецификации: `mvp-cli.md`, `mvp-angular.md` — критерии приёмки AC-* = Definition of Done.
6. Границы MVP: `docs/mvp-debt-scope.md` — что считаем долгом, что нет, как помечаем.
7. Контекст будущего (не реализовывать, но не закрывать двери): `docs/debtlens-vision-article.md`,
   `docs/di-and-feature-flag-analysis.md`, `docs/tech-debt-metrics.md`, `ROADMAP.md`.

При конфликте документов: скилл формата > спецификация MVP > план > остальные. Обнаружил
конфликт — останови работу, опиши в PR, не решай молча.

## 3. Общие правила процесса (обе стороны)

- Один этап плана = одна ветка `stage-{N}-{имя}` = один PR. Не смешивать этапы.
- PR-описание: что сделано по пунктам плана; какие AC закрыты и как проверить; известные
  ограничения; вывод тестов.
- Не выходить за рамки этапа. Увидел нужную вещь из будущего этапа — заведи issue, не реализуй.
- Любое изменение формата CLFG — только по процедуре: PR в JSON Schema → регенерация golden-файлов
  → issue `format-change` второй команде → зелёные contract-тесты обеих сторон. Менять формат
  «попутно» в PR с другой фичей запрещено.
- Нет теста — нет фичи. Для CLI это fixture-solution + golden; для UI — unit на чистых функциях
  worker-кода + e2e на golden.
- Секреты, токены, пути пользовательских машин — никогда не попадают в код, тесты и отчёты.

## 4. Definition of Done (общий, поверх AC этапа)

1. Сборка без warning'ов (обе стороны — warnings as errors / strict).
2. Все тесты зелёные локально и в CI; новый код покрыт тестами.
3. AC этапа из спецификации выполнены и перечислены в PR со способом проверки.
4. Документация обновлена, если поведение изменилось (`docs/warnings.md`, `docs/limitations.md`,
   README quickstart).
5. Для CLI с этапа 3 — dogfooding: `debtlens analyze DebtLens.sln` без падений, лог в PR.

## 5. Backend (`debtlens` CLI) — архитектура и правила

**Стиль: слоистый монолит со строгим правилом зависимостей «только вниз».**

```
┌───────────────────────────────────────────────┐
│ Presentation   DebtLens.Cli                   │  команды, парсинг аргументов, Spectre-вывод,
│                                               │  exit codes. НОЛЬ логики анализа.
├───────────────────────────────────────────────┤
│ Application    DebtLens.Application           │  use-case оркестраторы: AnalyzeUseCase,
│                                               │  DeadCodeUseCase… — связывают слои ниже,
│                                               │  прогресс/отмена, сборка summary.
├───────────────────────────────────────────────┤
│ Domain         DebtLens.Core                  │  модель графа (Node/Edge/Branch), правила
│                                               │  ID, confidence, чистые функции. Без I/O,
│                                               │  без Roslyn, только BCL.
├───────────────────────────────────────────────┤
│ Domain services DebtLens.Analysis             │  Roslyn-walkers, DiResolver, BranchExtractor
│                DebtLens.Reachability          │  достижимость, keep-эвристики
├───────────────────────────────────────────────┤
│ Infrastructure DebtLens.Formats               │  CLFG writer/reader, SARIF, mermaid,
│                DebtLens.Workspace             │  MSBuildWorkspace-загрузка, кэш, ФС
└───────────────────────────────────────────────┘
```

Правила слоёв: Cli → Application → (Analysis|Reachability) → Core; Formats/Workspace —
инфраструктура, доступна из Application, недоступна из Core. Core не ссылается ни на что.
Проверяется архитектурным тестом (NetArchTest) — он часть этапа 0.

Обязательные конвенции (детали — в скилле `debtlens-cli-development`):
- nullable enable, TreatWarningsAsErrors, analyzers; DI через Microsoft.Extensions.DependencyInjection;
- каждый публичный метод пайплайна принимает `CancellationToken`;
- вывод только через `IAnsiConsole` (инжектится), `Console.*` вне Cli-проекта запрещён;
- нерешённая ситуация анализа = warning `DLW0NN` + счётчик в summary, не молчаливый пропуск;
- exit codes: 0 успех / 1 ошибка / 2 аргументы / 3 degraded;
- запись файлов: temp + atomic rename; детерминизм вывода (сортировки из скилла формата).

Команды:
```bash
dotnet build                                # без warning'ов
dotnet test                                 # unit + integration (fixtures/golden)
dotnet run --project src/DebtLens.Cli -- analyze <sln>   # ручная проверка
./tools/update-golden.sh                    # регенерация эталонов (осознанно!)
```

## 6. Frontend (`debtlens-ui`) — архитектура и правила

**Стиль: standalone Angular 18+, feature-slices + worker-first ядро.**

```
core/clfg          типы (только codegen из схемы!), валидация ajv
core/workers       clfg.worker: распаковка, индексы, ВСЕ обходы графа
core/graph-view    чистые функции маппинга CLFG → Cytoscape
state/             signal-сторы (ReportStore, FlowStore, FiltersStore) — без NgRx
features/{load,dashboard,flow-explorer,dead-code,obsolete}   lazy-маршруты
shared/ui          таблица (CDK Virtual Scroll), бейджи, empty-state
```

Инварианты (блокеры ревью, детали — в скилле `debtlens-angular-ui`):
- worker-first: UI-поток никогда не итерирует полные массивы узлов/рёбер;
- офлайн: ни одного сетевого запроса в рантайме (e2e-проверка network);
- read-only: максимум действия — «скопировать команду CLI»;
- типы отчёта — только из `npm run sync-contract`, ручное дублирование запрещено;
- неизвестные kind/tag не роняют приложение (generic-рендер);
- URL = состояние экрана; каждая фича с empty-state и состоянием ошибки.

Команды:
```bash
npm run sync-contract    # скачать golden-артефакт CLI + codegen типов
npm run lint && npm test # ESLint + Vitest (unit + contract)
npm run e2e              # Playwright на golden-файлах
npm run build            # чистая статика
```

## 7. Чего агент НЕ делает никогда

- Не меняет `schemaVersion` и golden-файлы без процедуры из п.3.
- Не реализует мутации кода пользователя (obsolete-cascade, apply) — это фаза 2, вне MVP.
- Не добавляет сетевые вызовы в UI и телеметрию в CLI.
- Не подавляет warning'и без комментария-обоснования.
- Не переносит логику между слоями «для удобства» — сначала ADR в `docs/adr/`.
- Не коммитит напрямую в main.
