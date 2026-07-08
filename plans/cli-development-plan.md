# План разработки CLI `debtlens` — MVP

Каждый этап = одна или несколько итераций агента, завершается PR с зелёным Definition of Done.
Ссылки AC-* — критерии приёмки из спецификации MVP CLI (mvp-cli.md). Скиллы для агента указаны в начале этапа.

---

## Этап 0. Репозиторий и скелет

**Скиллы:** `debtlens-cli-development` (§ Conventions)
**Цель:** пустой, но «взрослый» репозиторий: сборка, тесты, CI, правила кода — до первой строчки анализа.

Задачи:
1. Создать solution по структуре: `DebtLens.Cli`, `DebtLens.Core`, `DebtLens.Analysis`, `DebtLens.Reachability`, `DebtLens.Formats`, `DebtLens.Rules.Abstractions` + два тестовых проекта + `tests/fixtures/`.
2. `Directory.Build.props`: net8.0, nullable enable, `TreatWarningsAsErrors`, analyzers (Microsoft.CodeAnalysis.NetAnalyzers), `InternalsVisibleTo` для тестов.
3. System.CommandLine: корневая команда, `--version`, заглушки подкоманд `analyze|dead-code|obsolete-report|flow` с `--help`.
4. Exit codes как enum + единый обработчик исключений (необработанное исключение → код 1 + краткое сообщение, стектрейс только при `--verbosity diag`).
5. CI (GitHub Actions): build + test на ubuntu и windows, кэш NuGet; job-заглушка `publish-golden`.
6. ADR-каталог `docs/adr/`, перенести ADR-1…4 из дизайн-документа; `docs/limitations.md` (пустой каркас).

DoD: `dotnet build` без warning; `debtlens --help` показывает 4 команды; CI зелёный на обеих ОС; пустой запуск любой команды возвращает код 2 (нет аргументов) с внятным сообщением.

---

## Этап 1. Загрузка solution + degraded-режим

**Скиллы:** `debtlens-cli-development` (§ Workspace)
**Цель:** надёжно открыть любой реальный .sln и честно отчитаться, что загрузилось.

Задачи:
1. `WorkspaceLoader`: MSBuildLocator.RegisterDefaults (с проверкой «уже зарегистрирован»), `MSBuildWorkspace.OpenSolutionAsync`, сбор `WorkspaceFailed`-диагностик.
2. Выбор TFM при multi-targeting (`--tfm`, default — старший net8.0+); проекты без поддерживаемого TFM → warning DLW003.
3. Классификация проектов: исполняемый / библиотека / тестовый (по OutputType и ссылкам на xunit/nunit/mstest) — понадобится этапу 5.
4. Прогон компиляций: проект с диагностиками Error исключается из анализа, попадает в список degraded; реализация exit code 3.
5. Fixture `Degraded` (2 проекта, один с ошибкой компиляции) + integration-тест на код 3 и состав summary.
6. Прогресс в терминале (Spectre.Console): по проектам, с таймингами при `--verbosity diag`; сквозной `CancellationToken` от Ctrl+C.
7. `summary.json` v0: список проектов, статусы, тайминги, `degraded`, `toolVersion`.

DoD: AC-8 зелёный; Ctrl+C на середине загрузки завершает процесс ≤ 5 сек; на solution самого DebtLens команда `analyze` доходит до «загружено N проектов» без падений.

---

## Этап 2. Доменная модель + формат CLFG v1 (контрактный этап)

**Скиллы:** `debtlens-clfg-format` (целиком), `debtlens-cli-development` (§ Format-IO)
**Цель:** опубликовать контракт: JSON Schema, writer/reader, golden-инфраструктура. После этого этапа стартует Angular-команда.

Задачи:
1. `DebtLens.Core`: записи `Node`, `Edge`, `Branch`, `Entrypoint`, `PackageRef`, enum'ы kind'ов — строго по скиллу формата.
2. Генератор стабильных ID: обёртка над `ISymbol.GetDocumentationCommentId()` + правила для безымянных сущностей (лямбды, top-level statements, minimal-API handlers) из скилла формата.
3. `ClfgWriter`: потоковая запись (Utf8JsonWriter) в zip — manifest.json, шарды nodes/edges по 50 000 записей, branches.json, entrypoints.json, packages.json; запись через temp-файл + atomic rename.
4. `ClfgReader` (для команд dead-code/flow/obsolete-report и для тестов round-trip).
5. JSON Schema формата в `docs/clfg-schema/` + аннотированный пример; unit-тест: writer-вывод валиден по схеме.
6. Детерминизм: стабильная сортировка узлов/рёбер (по ID, затем по site), `analyzedAt` только в manifest; тест AC-9 (два прогона → побайтовое равенство шардов).
7. Golden-инфраструктура: `GoldenComparer` (нормализация manifest), скрипт регенерации `tools/update-golden.ps1|sh`, CI-job `publish-golden` публикует артефакт `golden-clfg.zip` (schema + эталоны; пока — по fixture `Degraded`).

DoD: round-trip writer→reader без потерь; схема опубликована артефактом; AC-9 зелёный; задокументированы правила эволюции схемы (semver, §7 README пакета).

---

## Этап 3. Walkers: символы, операции, метрики + obsolete-report

**Скиллы:** `debtlens-cli-development` (§ Walkers), `debtlens-clfg-format` (§ Nodes/Edges)
**Цель:** из компиляции — узлы и «простые» рёбра; первая полезная команда.

Задачи:
1. `SymbolWalker`: обход `INamedTypeSymbol` всех проектов → узлы type/method/property/field/ctor; атрибут `[Obsolete]` → `node.obsolete = { isObsolete, message, isError }`; partial-типы схлопываются в один узел с несколькими locations.
2. Метрики: LOC по объединению спанов деклараций; cyclomatic complexity по подсчёту ветвящих IOperation.
3. `OperationWalker` по телам методов (включая локальные функции, лямбды, инициализаторы полей, primary constructors): `IInvocationOperation`→calls, `IObjectCreationOperation`→calls(ctor)+references(type), field/property reference→reads|writes (по контексту присваивания), method group/делегат→references c тегом `delegate`.
4. Generic-вызовы: ребро на `OriginalDefinition` + тег конкретных аргументов; extension-методы — на сам метод расширения.
5. Параллельная обработка проектов (Parallel.ForEachAsync), агрегация в общий граф без блокировок (per-project буферы → merge).
6. Fixtures `BasicWebApi` (пока без проверки DI-рёбер) и `ObsoleteZoo`; golden-тесты на оба.
7. Команда `obsolete-report`: чтение clfg, группировки `--group-by reason|project|namespace`, потребители = входящие рёбра; форматы table (Spectre)/json/md.

DoD: AC-6 зелёный; golden `BasicWebApi` содержит цепочку рёбер calls до уровня интерфейсов (без viaDi); покрытие DebtLens.Analysis ≥ 70% на этом этапе; время этапа walkers на fixture-наборе ≤ 10 сек.

---

## Этап 4. DI-резолюция, диспетчеризация интерфейсов, ветвления + flow

**Скиллы:** `debtlens-cli-development` (§ DiResolver, § Branches)
**Цель:** граф становится «цепочками выполнения»: интерфейс → реализация, вызов → условия пути.

Задачи:
1. `DiResolver`: сканирование вызовов на `IServiceCollection` — `Add{Scoped,Singleton,Transient}` (generic/typeof), `TryAdd*`, `AddHttpClient<,>`, keyed services; таблица `интерфейс → [регистрации {impl, lifetime, site, conditional, condition}]`.
2. Conditional-регистрации: регистрация внутри `if`/тернарника → `conditional:true` + текст условия (синтаксический, без вычисления).
3. Фабрики `AddX(sp => …)`: резолв, если тело — единственный `new T(...)`/return; иначе узел `di:unresolved` + warning DLW001.
4. `InterfaceDispatchLinker`: вызов метода интерфейса/абстрактного класса → рёбра на реализации из DI-таблицы (kind viaDi); нет регистрации → рёбра на все реализации в solution с тегом `dispatch:any`.
5. `BranchExtractor`: if/else, switch statement/expression, тернарники, pattern matching → коллекция branches; стек активных веток при обходе тела → `conditions[]` на каждом ребре метода; try/catch — ветка kind `try` с outcomes `normal|catch`.
6. Fixtures `MultiImpl` (две реализации + conditional + IEnumerable<T>) и `Branches`; golden-тесты.
7. Команда `flow`: поиск входа по имени/doc-ID/route, прямой обход с `--depth`, экспортёры json/clfg-фрагмент/mermaid (mermaid — подграф с подписями условий и DI).

DoD: AC-1 (полная цепочка с viaDi), AC-2, AC-3, AC-7 зелёные; на solution DebtLens команда `flow --entry` по собственному коду выдаёт осмысленную mermaid-диаграмму (smoke-тест на себе).

---

## Этап 5. Точки входа, достижимость, dead-code, SARIF

**Скиллы:** `debtlens-cli-development` (§ Reachability), `debtlens-clfg-format` (§ SARIF)
**Цель:** главная аналитическая ценность — недостижимый код с уверенностью и keep-причинами.

Задачи:
1. `EntrypointDetector`: контроллеры (наследники ControllerBase/Controller + route-атрибуты → tag `http:VERB route`), minimal API (`MapGet/MapPost/MapPut/MapDelete/MapGroup` — handler-метод или лямбда), `Program.Main`/top-level, `IHostedService`/`BackgroundService`, тестовые методы (`[Fact]/[Theory]/[Test]/[TestMethod]`), public API сборок-библиотек (по классификации этапа 1).
2. Обратная достижимость: BFS от корней по рёбрам calls/references/reads/writes/viaDi (по viaDi — в обе стороны: реализация жива, если жив интерфейсный вызов); множества `reachable`, `reachableOnlyFromTests`, `unreachable`.
3. Keep-эвристики (теги `keptBy:*`): typeof/nameof-упоминания; DTO в сигнатурах endpoint'ов и generic-аргументах сериализации; DI-регистрация; реализация framework-интерфейсов; `[DynamicallyAccessedMembers]`, `[JsonSerializable]`; partial с generated-половиной.
4. Confidence по правилам скилла: high (private/internal, 0 входящих, 0 эвристик) / medium (public в исполняемом приложении) / low (public в библиотеке или есть эвристика).
5. Команда `dead-code`: `--roots auto|entrypoints|public-api`, `--min-confidence`, форматы table/json/sarif; категория reachable-only-from-tests отдельной секцией.
6. SARIF-writer (Sarif.Sdk): правила DL0001 DeadCode, DL0002 ReachableOnlyFromTests, DL0003 ObsoleteWithConsumers; location = file+line узла.
7. Fixtures `DeadCode`, `TestsConsumers`, `MinimalApi`; golden + точностные тесты (100% precision на заведомо мёртвых, 0 high-FP на keep-кейсах).

DoD: AC-4, AC-5 зелёные; findings.sarif открывается в VS Code SARIF Viewer без ошибок; на solution DebtLens dead-code отчёт прогнан вручную и приложен к PR (dogfooding).

---

## Этап 6. Закалка: кэш, производительность, polish, релиз 0.1.0

**Скиллы:** `debtlens-cli-development` (§ Performance, § Release)
**Цель:** инструмент готов к чужим рукам.

Задачи:
1. Инкрементальный кэш: per-project хэш (csproj + файлы + toolVersion + schemaVersion) → `.debtlens/cache/`; при попадании — чтение узлов/рёбер проекта из кэша, пересборка только межпроектных рёбер; инвалидация по версии.
2. Перф-тест AC-10: скрипт-генератор синтетического sln (50 проектов, ~500 kLOC) в CI nightly; бюджеты: полный ≤ 5 мин, кэшированный ≤ 60 сек, RAM ≤ 4 ГБ (замер через `dotnet-counters`/GC stats в summary).
3. Параллелизм: degree = CPU, ограничение памяти через канал с backpressure при записи шардов.
4. UX-polish: прогресс-фазы, `--exclude` glob'ы, `--snippets` (опционально ±5 строк в узлы), сообщения warning'ов DLW* в docs.
5. `docs/limitations.md` финализировать (Scrutor/Autofac, рефлексия, dynamic, source generators частично, VB.NET нет).
6. README quickstart (3 команды до первой mermaid-диаграммы), примеры вывода.
7. Публикация: pack dotnet tool, версия из git-тега, push в NuGet (или внутренний feed) по тегу; артефакт golden-clfg.zip финальной схемы 1.0 (заморозка).

DoD: AC-9, AC-10, AC-11 зелёные; `dotnet tool install` с чистой машины → quickstart проходит за ≤ 10 минут; schemaVersion заморожена 1.0; тег v0.1.0.

---

## Сквозные правила всех этапов

1. Каждая задача — отдельный коммит; этап — PR с описанием: что сделано, какие AC закрыты, что отложено.
2. Новая возможность анализа = новая fixture или расширение существующей. Нет fixture — нет фичи.
3. Изменение формата после этапа 2 = PR со схемой + регенерация golden + уведомление UI-команды (issue с меткой `format-change`).
4. Любая нерешённая ситуация анализа — не молчаливый пропуск, а warning с кодом DLW* и счётчиком в summary.
5. Dogfooding: начиная с этапа 3 каждый PR включает прогон `analyze` на solution самого DebtLens; падение — блокер.
