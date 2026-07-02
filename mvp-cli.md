# DebtLens MVP — Спецификация 1/2: CLI (`debtlens`)

**Версия документа:** 1.0 · **Дата:** 2026-06-10 · **Статус:** Ready for development
**Тип поставки:** .NET global/local tool (`dotnet tool install debtlens`)
**Целевой рантайм инструмента:** .NET 8 (LTS) · **Анализируемые solution:** .NET 8+

---

## 1. Идея

CLI — ядро платформы и единственный источник истины. В MVP он делает четыре вещи:

1. **`analyze`** — загружает `.sln`, строит полный граф кода (узлы: проекты, типы, методы, свойства, поля, endpoints; рёбра: вызовы, чтения/записи, наследование, DI-инъекции и регистрации) и сохраняет его в файл формата **CLFG v1** + сопутствующий **SARIF** с находками.
2. **`dead-code`** — на основе графа вычисляет недостижимый код от множества корней (endpoints, Main, hosted services, тесты, public API библиотек) с keep-эвристиками против ложных срабатываний и уровнем уверенности по каждой находке.
3. **`obsolete-report`** — инвентаризация всех `[Obsolete]`-символов с извлечением причины, группировкой и списком оставшихся потребителей каждого символа.
4. **`flow`** — выгрузка одной цепочки выполнения от заданной точки входа (подграф CLFG) для быстрой проверки без GUI; формат вывода: clfg-фрагмент, json или mermaid.

Мутации кода (каскадный Obsolete, apply) — **вне MVP** (фаза 2), но формат changeset и поле `confidence` проектируются сейчас, чтобы фаза 2 не потребовала миграции формата.

**Ценность MVP:** разработчик за одну команду получает файл, который полностью описывает «как устроено движение кода» в его solution, и может убедиться в трёх вещах: что мёртвого кода столько-то, что Obsolete-долг такой-то, и что цепочка любого endpoint прослеживается до листьев.

## 2. Техническая реализация

### 2.1 Структура solution инструмента

```
DebtLens.sln
├── src/
│   ├── DebtLens.Cli/                 # точка входа, System.CommandLine
│   ├── DebtLens.Core/                # доменная модель: Node, Edge, Branch, Entrypoint, ids
│   ├── DebtLens.Analysis/            # Roslyn-пайплайн (workspace, walkers, DI-резолвер, CFG)
│   ├── DebtLens.Reachability/        # достижимость, dead-code, keep-эвристики
│   ├── DebtLens.Formats/             # writer/reader CLFG v1, SARIF writer, mermaid exporter
│   └── DebtLens.Rules.Abstractions/  # IDebtRule — публикуется, но в MVP правил минимум
├── tests/
│   ├── DebtLens.Analysis.Tests/      # unit на walkers и DI-резолвер
│   ├── DebtLens.Integration.Tests/   # анализ эталонных fixture-solution
│   └── fixtures/                     # 6–8 мини-solution (см. §2.9)
└── docs/clfg-schema/                 # JSON Schema формата + примеры
```

### 2.2 Ключевые пакеты

| Пакет | Назначение |
|---|---|
| Microsoft.CodeAnalysis.CSharp.Workspaces | семантическая модель, IOperation |
| Microsoft.CodeAnalysis.Workspaces.MSBuild + Microsoft.Build.Locator | загрузка .sln реальным MSBuild |
| System.CommandLine | разбор команд, `--help`, completion |
| Spectre.Console | прогресс-бары, таблицы в терминале |
| System.Text.Json (source-gen контекст) | сериализация CLFG без рефлексии |
| Sarif.Sdk (Microsoft.CodeAnalysis.Sarif) | корректный SARIF 2.1 |

Принципы кода: nullable enable, analyzers + warnings as errors, DI через `Microsoft.Extensions.DependencyInjection` в самом инструменте, весь пайплайн — async с `CancellationToken` сквозь все слои (Ctrl+C должен корректно прерывать анализ).

### 2.3 Команды MVP — контракт

```
debtlens analyze <solution.sln>
    --output <dir>            # по умолчанию ./.debtlens/
    --tfm net8.0              # какой TFM брать при multi-targeting (default: старший)
    --include-tests true      # тестовые проекты входят в граф (default: true)
    --exclude "**/Migrations/**"   # glob-исключения, повторяемый
    --snippets false          # включать сниппеты кода в узлы (default: false — приватность)
    --verbosity quiet|normal|diag

debtlens dead-code
    --input <dir|file.clfg>   # default: ./.debtlens/
    --roots auto              # auto|entrypoints|public-api (auto = entrypoints + public API библиотек)
    --min-confidence high     # high|medium|low — что включать в отчёт
    --format table|sarif|json # table — в терминал

debtlens obsolete-report
    --input <dir|file.clfg>
    --group-by reason|project|namespace
    --format table|json|md

debtlens flow
    --input <dir|file.clfg>
    --entry "Shop.Api.OrdersController.GetById"   # имя или doc-comment-ID или route "GET /api/orders/{id}"
    --depth 0                 # 0 = до листьев
    --format mermaid|json|clfg
```

**Exit codes:** 0 — успех; 1 — ошибка анализа (sln не загрузился); 2 — некорректные аргументы; 3 — частичный успех (часть проектов с ошибками компиляции, отчёт сформирован с пометкой `"degraded": true`). Коды фиксируются в контракте — на них завязываются CI quality gates фазы 2.

### 2.4 Пайплайн `analyze`

```
1. MSBuildLocator.RegisterDefaults() → MSBuildWorkspace.OpenSolutionAsync
2. Валидация: все ли проекты загрузились; диагностики компиляции уровня Error
   → если есть Error-проекты: продолжаем без них, отчёт получает "degraded"
3. Параллельно по проектам (Parallel.ForEachAsync, степень = CPU):
   a. SymbolWalker: обход всех типов → узлы Type/Method/Property/Field
      + атрибуты ([Obsolete] → node.obsolete = { isObsolete, message })
      + метрики (LOC по span, cyclomatic по IOperation)
   b. OperationWalker по телам методов:
      IInvocationOperation        → edge calls
      IObjectCreationOperation    → edge calls (на ctor) + references (на тип)
      IFieldReference/IProperty…  → edges reads/writes (по Value usage)
      IMethodReference (делегаты) → edge references c тегом delegate
   c. BranchExtractor: IConditionalOperation/ISwitchOperation → branches[],
      привязка условий пути к рёбрам метода (стек активных веток при обходе)
4. EntrypointDetector:
   – контроллеры: наследники ControllerBase + атрибуты маршрутов → tag http:VERB route
   – minimal API: вызовы MapGet/MapPost/MapGroup → endpoint-узел + edge на handler
   – Program.Main / top-level statements, IHostedService/BackgroundService
   – тесты: [Fact]/[Theory]/[Test]/[TestMethod]
5. DiResolver (см. 2.5): таблица регистраций → рёбра viaDi
6. InterfaceDispatchLinker: вызов интерфейсного метода → рёбра на реализации
   (через DI-таблицу, если есть; иначе на все реализации в solution с тегом dispatch:any)
7. PackageUsageMapper: символ.ContainingAssembly → PackageReference → edges usesPackage
8. Запись: clfg.zip (manifest.json, nodes-NNN.json, edges-NNN.json, branches.json,
   entrypoints.json, packages.json) + findings.sarif + summary.json
```

Шардинг: по 50 000 записей на файл. Запись потоковая (Utf8JsonWriter), пиковая память не зависит от размера графа.

### 2.5 DiResolver — правила MVP

Поддерживаются: `Add{Scoped,Singleton,Transient}<TI,TImpl>()`, generic и `typeof`-перегрузки, `TryAdd*`, `AddHttpClient<TI,TImpl>`, keyed services (`AddKeyedScoped`). Фабрики-лямбды: если тело — `new TImpl(...)` или единственный return — резолвим; иначе узел-заглушка `di:unresolved`. Регистрация внутри `if`/тернарника → `conditional: true` + текст условия. Scrutor/Autofac — **вне MVP**, фиксируется как known limitation в README; их регистрации дадут `dispatch:any`-рёбра (на все реализации), то есть граф остаётся полным, но менее точным.

### 2.6 Достижимость и keep-эвристики (`dead-code`)

Обратная достижимость BFS от корней по рёбрам calls/references/reads/writes/viaDi/tests. Keep-эвристики (символ жив, но с тегом причины): упомянут в `typeof()`/`nameof()`; тип сериализуемого DTO (используется как generic-аргумент в JSON/сериализации или возвращается endpoint'ом); зарегистрирован в DI; реализует интерфейс фреймворка (IHostedService, IMiddleware…); атрибуты `[DynamicallyAccessedMembers]`, `[JsonSerializable]`; partial-типы с другой половиной от source generator.

Confidence: **high** — private/internal символ, ноль входящих рёбер, ни одна эвристика не сработала; **medium** — public в исполняемом приложении без потребителей; **low** — public в библиотеке или сработала эвристика. Отдельная категория отчёта: `reachable-only-from-tests`.

### 2.7 Производительность и инкрементальность

Цели MVP: solution на 50 проектов / ~500 kLOC — полный `analyze` ≤ 5 минут на 8-ядерной машине, ≤ 4 ГБ RAM. Кэш: по каждому проекту хэш (csproj + список файлов + их хэши + версия инструмента); при совпадении узлы/рёбра проекта читаются из `.debtlens/cache/`, пересобираются только межпроектные рёбра. Инвалидация всего кэша при смене `toolVersion` или `schemaVersion`.

### 2.8 Логирование и диагностика

`--verbosity diag` пишет `analysis.log`: тайминги по фазам и проектам, список нерезолвленных DI-регистраций, список символов, отсечённых glob-исключениями. Каждая нерешённая ситуация — это warning с кодом (`DLW001 UnresolvedDiFactory`, `DLW002 ProjectCompilationErrors`, …), коды документируются.

### 2.9 Тестовая стратегия

Fixtures — мини-solution в `tests/fixtures/`, каждый проверяет один аспект:

| Fixture | Что проверяет |
|---|---|
| `BasicWebApi` | контроллер → сервис → репозиторий, 1 интерфейс/1 реализация |
| `MultiImpl` | IEnumerable<T>, две регистрации, conditional-регистрация в if |
| `Branches` | if/switch/pattern matching → корректные conditions на рёбрах |
| `DeadCode` | заведомо мёртвые private/internal + keep-кейсы (typeof, DTO, DI) |
| `ObsoleteZoo` | Obsolete с message/без, на классах/методах/свойствах |
| `MinimalApi` | MapGet/MapGroup, handler-лямбды и методы |
| `Tests​Consumers` | символ, достижимый только из xunit-тестов |
| `Degraded` | один проект с ошибкой компиляции → exit code 3 |

Integration-тест = `analyze` fixture → сравнение с эталонным CLFG (golden file, нормализованный). Unit-тесты walkers — через `CSharpCompilation.Create` на сниппетах. Цель покрытия: ≥ 80% по DebtLens.Analysis и DebtLens.Reachability.

## 3. Критерии приёмки

**AC-1 (analyze, базовый).** Дано solution `BasicWebApi`. Когда выполняется `debtlens analyze`, тогда: exit code 0; в `--output` созданы clfg.zip, findings.sarif, summary.json; clfg валиден по JSON Schema из `docs/clfg-schema`; в графе присутствует непрерывная цепочка рёбер `OrdersController.GetById → IOrderService.Get → (viaDi) OrderService.Get → IOrderRepository.Get → (viaDi) OrderRepository.Get`.

**AC-2 (DI).** В fixture `MultiImpl` вызов `INotifier.Send` имеет рёбра на обе реализации; ребро на реализацию, зарегистрированную внутри `if (config["x"])`, имеет `viaDi.conditional == true` и непустой `viaDi.site`.

**AC-3 (ветвления).** В fixture `Branches` вызов внутри `else`-ветки несёт `conditions[0].outcome == "false"` и `branchId`, существующий в коллекции `branches`; switch с 3 секциями порождает 1 branch-узел с 3 outcomes.

**AC-4 (dead-code, точность).** На fixture `DeadCode`: все 100% заведомо мёртвых символов найдены с `confidence: high`; ни один keep-кейс (DTO, typeof-упоминание, DI-регистрация) не попал в high; каждый keep-кейс несёт тег `keptBy:*`.

**AC-5 (только тесты).** На fixture `TestsConsumers` символ попадает в категорию `reachable-only-from-tests`, не в dead-code.

**AC-6 (obsolete-report).** На `ObsoleteZoo`: каждый Obsolete-символ в отчёте с извлечённым message (или `"<none>"`); `--group-by reason` объединяет одинаковые message; для каждого символа перечислены актуальные потребители (узлы с входящими рёбрами).

**AC-7 (flow).** `debtlens flow --entry "GET /api/orders/{id}" --format mermaid` выводит валидную mermaid-диаграмму, содержащую все узлы цепочки из AC-1; `--depth 1` ограничивает граф одним шагом.

**AC-8 (degraded).** На fixture `Degraded`: exit code 3, summary.json содержит `"degraded": true` и список проектов с ошибками; узлы остальных проектов присутствуют.

**AC-9 (детерминизм).** Два последовательных `analyze` без изменения кода дают побайтово идентичные nodes/edges-файлы (поле `analyzedAt` вынесено в manifest и исключается из сравнения).

**AC-10 (производительность).** На эталонном sln (50 проектов, генерируется скриптом в CI) полный analyze ≤ 5 мин, повторный с кэшем ≤ 60 сек, RAM ≤ 4 ГБ.

**AC-11 (UX).** `debtlens --help` и `--help` каждой команды описывают все опции; прогресс анализа отображается по проектам; Ctrl+C завершает работу ≤ 5 сек без повреждения частично записанных файлов (запись через temp + atomic rename).

## 4. Дополнительная информация

**Версионирование формата.** `schemaVersion` по semver; MVP замораживает `1.0` после прохождения AC; любые изменения — minor с обратной совместимостью чтения. JSON Schema публикуется вместе с инструментом — Angular-приложение валидирует файл по ней.

**Приватность.** По умолчанию в отчёт попадают только сигнатуры, пути и номера строк, без текста кода (`--snippets false`). Это важно для команд, которым нельзя выгружать исходники в сторонние просмотрщики.

**Дистрибуция.** NuGet-пакет dotnet tool; версия инструмента вшивается в manifest каждого отчёта. CI: GitHub Actions — build, тесты, прогон на fixtures, перф-тест AC-10 (nightly), публикация по тегу.

**Документация MVP (обязательна):** README с quickstart (3 команды до первой картинки в GUI), `docs/clfg-schema/` со схемой и аннотированным примером, `docs/limitations.md` — честный список: Scrutor/Autofac, рефлексия, dynamic, source generators (частично), VB.NET не поддерживается.

## 5. Доп. шаги реализации (порядок работ, ~6 итераций)

1. **Скелет:** solution, System.CommandLine, загрузка sln через MSBuildWorkspace, вывод списка проектов/диагностик, exit codes. Уже здесь — fixture `Degraded`.
2. **Модель + формат:** Node/Edge/Branch, doc-comment-ID генератор, потоковый writer/reader CLFG, JSON Schema, golden-file инфраструктура тестов.
3. **Walkers:** SymbolWalker + OperationWalker + метрики; fixtures `BasicWebApi`, `ObsoleteZoo`; команда `obsolete-report`.
4. **DI + dispatch + ветвления:** DiResolver, InterfaceDispatchLinker, BranchExtractor; fixtures `MultiImpl`, `Branches`, `MinimalApi`; команда `flow` (mermaid).
5. **Достижимость:** EntrypointDetector, BFS, keep-эвристики, confidence; fixtures `DeadCode`, `TestsConsumers`; команда `dead-code` + SARIF.
6. **Закалка:** кэш/инкрементальность, параллелизм, перф-тест, детерминизм (AC-9/10), polish CLI UX, документация, публикация 0.1.0.

Параллельно с итерацией 2 Angular-команда получает JSON Schema и пакет эталонных CLFG-файлов с fixtures — фронтенд не ждёт готового анализатора.
