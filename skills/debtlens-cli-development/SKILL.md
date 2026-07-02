---
name: debtlens-cli-development
description: Правила и паттерны разработки CLI-инструмента DebtLens на .NET 8 — структура solution, конвенции кода, загрузка .sln через MSBuildWorkspace, обход семантической модели Roslyn (SymbolWalker/OperationWalker), статическая DI-резолюция, извлечение ветвлений, достижимость и keep-эвристики dead-code, производительность, тестирование на fixtures и golden-файлах. ОБЯЗАТЕЛЬНО используй этот скилл при любой задаче в репозитории debtlens CLI: новые команды, walkers, анализаторы, работа с Roslyn/Microsoft.CodeAnalysis, fixtures, перф-оптимизации, исправление багов анализа. Применяй вместе со скиллом debtlens-clfg-format, когда код пишет или читает отчёт.
---

# DebtLens CLI — паттерны разработки

Перед задачей: прочитай план этапа в `plans/cli-development-plan.md` и релевантные секции ниже.
Контракт формата — в скилле `debtlens-clfg-format`, он первичен.

## Conventions — правила кода (всегда)

- net8.0, `nullable enable`, `TreatWarningsAsErrors=true`, NetAnalyzers включены. Подавление warning'а — только с комментарием-обоснованием.
- Проекты: Cli (только команды/UX) → Analysis/Reachability/Formats (логика) → Core (модель). Зависимости строго вниз; Core не ссылается ни на что, кроме BCL.
- Весь пайплайн async, `CancellationToken` — обязательный параметр каждого публичного метода анализа, прокидывается до самых глубоких циклов (`ct.ThrowIfCancellationRequested()` в обходах).
- Никаких `Console.Write` вне Cli-проекта; вывод — через `IAnsiConsole` (Spectre), инжектится для тестируемости.
- Exit codes: 0 успех, 1 ошибка анализа, 2 аргументы, 3 degraded. Новые коды не вводить без ADR.
- Нерешённая ситуация анализа = warning с кодом `DLW0NN` (реестр в `docs/warnings.md`) + счётчик в summary. Молчаливый пропуск запрещён.
- Каждая фича анализа подтверждается fixture-solution. Нет fixture — нет merge.

## Workspace — загрузка solution

```csharp
// Ровно один раз на процесс, до любых типов Microsoft.Build:
if (!MSBuildLocator.IsRegistered) MSBuildLocator.RegisterDefaults();
using var workspace = MSBuildWorkspace.Create();
workspace.WorkspaceFailed += (_, e) => failures.Add(e.Diagnostic); // копить, не бросать
var solution = await workspace.OpenSolutionAsync(path, progress, ct);
```

Грабли: MSBuildLocator нельзя вызывать после загрузки сборок MSBuild — регистрация в самом
начале Main, до DI-контейнера. Multi-targeting: `OpenSolutionAsync` даёт по проекту на TFM —
фильтруй по выбранному (`--tfm`), дубликаты по имени проекта отбрасывай с warning DLW003.
Компиляция с Error-диагностиками → проект в degraded-список, анализ продолжается без него (exit 3).
Классификация проекта: тестовый = ссылка на xunit/nunit/mstest пакеты; исполняемый = OutputType Exe
или Microsoft.NET.Sdk.Web; остальное — библиотека. Классификация нужна Reachability (public-api корни).

## Walkers — извлечение узлов и рёбер

SymbolWalker: обходи `compilation.Assembly.GlobalNamespace` рекурсивно; только символы с
`Locations.Any(l => l.IsInSource)` (не metadata). Partial-тип — один узел, все locations.
`GetAttributes()` → Obsolete: message = первый конструкторный аргумент, isError = второй.

OperationWalker: на каждый метод `semanticModel.GetOperation(methodBodySyntax)` → рекурсивный обход
IOperation-дерева. Не забудь тела: локальные функции, лямбды, property-аксессоры, инициализаторы
полей/свойств, primary constructor parameters, expression-bodied члены.

Маппинг операций → рёбра:

| IOperation | Edge |
|---|---|
| IInvocationOperation | calls на `TargetMethod.OriginalDefinition` |
| IObjectCreationOperation | calls на ctor + references на тип |
| IPropertyReferenceOperation | reads или writes (см. ниже) |
| IFieldReferenceOperation | reads/writes |
| IMethodReferenceOperation (делегат/method group) | references + тег delegate |
| IInvocationOperation на extension | calls на сам extension-метод |

reads vs writes: поднимись к родителю — `ISimpleAssignmentOperation.Target`/`ref`/`out` → writes;
ICompoundAssignment/IIncrementOrDecrement → оба ребра. Generic: ребро на OriginalDefinition,
конкретные аргументы — тегом `genericArgs:{...}` (для DTO-keep-эвристик).

Параллелизм: `Parallel.ForEachAsync` по проектам, каждый пишет в свой per-project буфер
(List без локов), merge после. Семантические модели не шарить между потоками.

## DiResolver — статическая DI-резолюция

Распознавай вызовы, чей receiver-тип — `IServiceCollection` (включая chaining):
`AddScoped/AddSingleton/AddTransient` (generic `<TI,TImpl>`, `<TImpl>`, перегрузки с typeof),
`TryAdd*`, `AddHttpClient<TI,TImpl>`, `AddKeyedScoped/Singleton/Transient`.

Фабрика-лямбда `Add*(sp => …)`: если тело — единственный `new T(...)` или `return new T(...)` →
реализация T; иначе узел-заглушка с тегом `di:unresolved` + DLW001. Условность: поднимайся по
синтаксическим родителям до тела метода; встретил IfStatement/ConditionalExpression → conditional=true,
condition = текст условия (`.ToString()`, обрезка 200 симв.). Таблица: интерфейс → список регистраций
(impl, lifetime, site, conditional, condition). Несколько регистраций → у viaDi-рёбер заполняй
alternatives. Регистрации через Scrutor/Autofac НЕ поддерживаются в MVP — не пытайся, это known
limitation (docs/limitations.md); такие интерфейсы получат dispatch:any.

InterfaceDispatchLinker: вызов interface/abstract-метода → если есть DI-записи: viaDi-рёбра на
каждую реализацию; нет — рёбра на все реализации в solution (`SymbolFinder.FindImplementationsAsync`)
с тегом dispatch:any. Реализация определяется через `FindImplementationForInterfaceMember`.

## Branches — ветвления и условия пути

При обходе тела метода держи стек активных веток `Stack<(branchId, outcome)>`. Вход в then-ветку
IConditionalOperation → push (B, "true"); else → ("false"); ISwitch — по секциям ("case {label}");
try → ("normal"), catch-клаузы → ("catch"). Каждое создаваемое ребро получает snapshot стека в
conditions. Branch-узел создаётся один на точку ветвления (нумерация по порядку в исходнике —
правило ID в скилле формата §4). НЕ делай символьное выполнение и не вычисляй условия — только
структурная привязка.

## Reachability — достижимость, keep-эвристики, confidence

Корни (по `--roots auto`): entrypoints (http/main/hosted/test) + public API проектов-библиотек.
BFS назад-вперёд: жив = достижим из корня по calls/references/reads/writes/viaDi/tests; для viaDi
реализация жива, если жив интерфейсный вызов И регистрация достижима. Отдельное множество —
достижимое только из test-корней → категория reachable-only-from-tests (не dead!).

Keep-эвристики (порядок применения не важен, каждая даёт тег):
1. `keptBy:nameof` — символ в typeof()/nameof() где-либо;
2. `keptBy:serialization` — тип встречается в сигнатуре endpoint'а (параметр/возврат, включая
   generic-раскрутку ActionResult<T>, Task<T>, IEnumerable<T>) или generic-аргументом
   JsonSerializer/TypedResults-вызовов;
3. `keptBy:di` — тип зарегистрирован в DI;
4. `keptBy:framework` — реализует IHostedService/IMiddleware/IHealthCheck/etc (список в коде, расширяемый);
5. `keptBy:generated` — partial с половиной из generated-файла (`.g.cs`, `[GeneratedCode]`);
6. атрибуты DynamicallyAccessedMembers/JsonSerializable на типе или контейнере.

Confidence: **high** = private/internal + 0 входящих рёбер + 0 keep-тегов;
**medium** = public в исполняемом проекте, 0 потребителей вне своего проекта;
**low** = public в библиотеке ИЛИ есть keep-тег. dead-code отчёт по умолчанию показывает high.
Точностное требование: 0 high-находок на keep-кейсах fixtures — это тест, а не пожелание.

## Performance

- Запись CLFG — потоковая (Utf8JsonWriter поверх ZipArchive entry), никаких полных списков
  сериализуемых DTO в памяти; пиковая память не зависит от размера графа.
- Атомарность: писать в `{output}.tmp`, затем File.Move с overwrite — Ctrl+C не оставляет битых файлов.
- Кэш: ключ = SHA256(csproj + упорядоченные (path,hash) файлов + toolVersion + schemaVersion);
  значение — per-project шарды узлов/рёбер. Межпроектные рёбра (viaDi, dispatch, usesPackage)
  пересобираются всегда — они зависят от чужих проектов.
- Бюджеты (CI nightly): 50 проектов/500 kLOC → ≤5 мин полный, ≤60 сек кэшированный, ≤4 ГБ RAM.
  Регрессия бюджета — блокер релиза.

## Testing

- Unit walkers: `CSharpCompilation.Create` на сниппетах кода (без MSBuild) — быстро, точечно.
- Integration: `analyze` на fixture-solution → GoldenComparer с эталоном. Эталоны регенерируются
  только скриптом tools/update-golden, diff эталонов ревьюится как код.
- Fixtures: BasicWebApi, MultiImpl, Branches, DeadCode, ObsoleteZoo, MinimalApi, TestsConsumers,
  Degraded. Новая возможность → новая fixture или расширение существующей в том же PR.
- Дogfooding: с этапа 3 каждый PR гоняет analyze на solution самого DebtLens (smoke).
- Покрытие: ≥80% Analysis и Reachability к релизу.

## Release

dotnet tool pack; версия из git-тега (MinVer); manifest каждого отчёта несёт toolVersion.
Перед тегом: AC-чеклист спецификации MVP пройден, limitations.md актуален, golden-артефакт
финальной схемы 1.0 опубликован и заморожен.
