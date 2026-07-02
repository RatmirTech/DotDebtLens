# DebtLens — анализ DI и фича-флагов (дизайн-аддендум)

Дополняет основной дизайн и контракт CLFG. Описывает, как анализатор справляется со сложными
DI-паттернами и FeatureManagement. Расширяет формат новыми видами узлов/рёбер (minor-инкремент схемы).

---

## Часть A. DI-паттерны

База (безусловный `AddScoped<TI,TImpl>`, условные регистрации, фабрики, keyed, IEnumerable) описана
в скилле `debtlens-cli-development`. Здесь — сложные паттерны и стратегия деградации.

### A.1 Декоратор (Scrutor `.Decorate`)

Не «интерфейс → реализация», а **упорядоченная цепочка обёрток**. Обнаружение: вызовы
`.Decorate<TI,TDecorator>()` / `TryDecorate`. Порядок Decorate определяет порядок вложенности.

Расширение формата: ребро `viaDi` получает поле
```jsonc
"chain": ["T:App.LoggingService", "T:App.CachingService", "T:App.RealService"]
```
Flow Explorer рисует фактический порядок выполнения: вызов `IService.Do()` входит в первый декоратор,
тот вызывает внутренний и так до настоящей реализации. Без chain граф соврёт, что выполнится первым.

### A.2 Открытые генерики и keyed

`AddScoped(typeof(IRepo<>), typeof(Repo<>))` — сопоставление использования закрытого `IRepo<Order>`
с открытой реализацией; `viaDi.genericBinding` хранит привязку. Keyed (.NET 8): `[FromKeyedServices("k")]`
и `GetKeyedService("k")` → резолв по ключу, `viaDi.key = "k"`.

### A.3 Service locator

`provider.GetService<T>()` / `GetRequiredService<T>()` резолвится через DI-таблицу как обычная
инъекция, но ребро помечается тегом `service-locator` — это одновременно и связь для графа, и
debt-smell для правила каталога (скрытая зависимость, недружелюбна к тестам).

### A.4 Options pattern

`IOptions<TSettings>` / `IOptionsSnapshot` / `IOptionsMonitor` → `TSettings` это привязанный к конфигу
класс настроек. Тип получает `keptBy:config` (не мёртвый, хотя инстанцируется только биндингом) и
ребро `configures` на секцию конфигурации.

### A.5 MediatR и диспетчеризация по типу сообщения (важно — плагин фазы 2)

`_mediator.Send(new FooCommand())` — это «DI + диспетчеризация по типу сообщения». Цепочка обязана
уйти в `IRequestHandler<FooCommand, TResponse>`, иначе граф упирается в `Send` и обрывается. Так как
MediatR вездесущ в enterprise .NET, без линкера call-граф бесполезен на половине кодовой базы.

Линкер (плагин): тип аргумента `Send`/`Publish` → найти `IRequestHandler<T,_>`/`INotificationHandler<T>` →
рёбра viaDi на хендлер(ы) с тегом `mediatr`. Pipeline behaviors (`IPipelineBehavior<,>`) моделируются
как декораторы (A.1) — цепочка behavior'ов вокруг хендлера.

### A.6 Стратегия деградации (convention-регистрации)

Scrutor `Scan().FromAssemblies(...).AddClasses().AsImplementedInterfaces()` статически не
разворачивается без эмуляции правил сканирования. MVP:
1. обнаружить факт scan → пометить затронутые сборки тегом `di:convention`;
2. интерфейсы из этих сборок связать со **всеми** реализациями (`dispatch:any`);
3. граф остаётся полным (ни одна связь не потеряна), но менее точным;
4. **dead-code никогда не стреляет high-confidence по `dispatch:any`-целям** — это инвариант.

В `docs/limitations.md`: «convention-based и сторонние контейнеры (Autofac modules) дают dispatch:any».
Фаза 3+ может частично эмулировать частые фильтры (`AsImplementedInterfaces`, `AsSelf`, `Where(...)`).

### A.7 Сводка точности

| Паттерн | MVP | Точность |
|---|---|---|
| `Add*<TI,TImpl>`, TryAdd, фабрика-new | да | точно |
| условная регистрация (if/config) | да | точно + флаг conditional |
| keyed, открытые генерики, IEnumerable | да | точно |
| декоратор (Scrutor) | да | точно (chain) |
| service locator, IOptions | да | точно + теги |
| MediatR | фаза 2 (плагин) | точно с плагином, иначе обрыв на Send |
| convention scan, Autofac | нет | dispatch:any (полно, неточно) |

---

## Часть B. FeatureManagement

### B.1 Что детектируем

- **Inline-гейты:** `IFeatureManager`/`IFeatureManagerSnapshot`.`IsEnabled(Async)("FLAG")`.
- **Атрибуты:** `[FeatureGate("FLAG")]` на контроллере/action.
- **Кастомные обёртки:** настраиваемый список сигнатур (многие команды оборачивают IFeatureManager
  своим интерфейсом) — конфиг `featureApis` в `.debtlens/config`.
- **Razor `<feature>`-tag helper** — вне MVP (отдельный синтаксис разметки).

### B.2 Разрешение имени флага

Имя обязано сворачиваться в константу: `semanticModel.GetConstantValue()` покрывает строковые
литералы, `const`-поля (`FeatureFlags.Jira`), `nameof(...)`. Если имя вычисляемое (переменная,
конкатенация, из аргумента) → узел-ветка `flag:dynamic`, warning `DLW010 DynamicFeatureFlag`, в
матрицу окружений не попадает (но в графе ветка остаётся).

### B.3 Feature-branch в графе

Гейт моделируется как ветвление особого вида (расширение branches):
```jsonc
{ "id": "B:M:App.OrderService.Print()#1",
  "method": "M:App.OrderService.Print()",
  "kind": "feature",
  "flag": "SOFTW_JIRA_4421",
  "expr": "_featureManager.IsEnabledAsync(\"SOFTW_JIRA_4421\")",
  "location": { "file": "OrderService.cs", "line": 88 },
  "outcomes": ["enabled", "disabled"] }
```
Рёбра под гейтом несут `conditions: [{ branchId, flag: "SOFTW_JIRA_4421", outcome: "enabled" }]`.

### B.4 Матрица «флаг × окружение»

Парсим конфиги (по умолчанию все `appsettings*.json`; путь секции настраивается — `FeatureManagement`
для MS-библиотеки или ваш кастомный). Окружение выводится из имени файла (`appsettings.Production.json`)
или из явного списка. Значения:
```
true | false | filtered (targeting/percentage — не сводится к статическому bool) | absent
```
`filtered` помечается `runtime-conditional` — статически жив, вердикт не выносим.

### B.5 Вердикты (пересечение кода и матрицы)

| Условие | Вердикт | Действие |
|---|---|---|
| флаг `false` во всех известных окружениях | **dead-by-flag** | гейтнутый код — кандидат на удаление |
| флаг `true` во всех окружениях | **stale flag** | убрать флаг и выключенный путь (дешёвый долг) |
| флаг в коде, нет в конфигах | **undefined flag** | риск: зависит от дефолта/рантайма |
| флаг в конфиге, нет ни в коде, ни в client-endpoint | **orphan config flag** | шум конфигурации |
| смешанные значения | **active toggle** | живой тумблер, не трогать |

`dead-by-flag` — отдельная категория dead-code; уверенность зависит от **покрытия окружений**:
вердикт всегда сопровождается «проверено N/M конфигов». 2 из 5 → «мёртв в 2 окружениях», не абсолют.

### B.6 Флаги, отдаваемые контроллером (ваш второй случай)

Паттерн: action перебирает секцию конфига (`IConfiguration.GetSection("Features").GetChildren()`,
или возвращает словарь `FeatureManagement`) и сериализует в ответ. Детектируем → такие флаги
получают `consumedBy: client-endpoint`. Это критично: без этого они выглядели бы как orphan, хотя
**используются клиентом**. В каталоге флагов у каждого — классификация потребителя:
```
consumedBy: ["code-gate", "client-endpoint", "config-only"]   // может быть несколько
```

### B.7 Каталог флагов (выход для UI и отчётов)

```jsonc
{ "flag": "SOFTW_JIRA_4421",
  "consumedBy": ["code-gate"],
  "codeGates": ["B:M:App.OrderService.Print()#1"],
  "environments": { "Development": true, "Staging": false, "Production": false },
  "envCoverage": "3/5",
  "verdict": "active-toggle",
  "gatedLoc": 124 }
```
Метрики §4 документа метрик (Dead-by-flag LOC, Stale Flag Count, Orphan, Undefined) считаются прямо
из этого каталога.

### B.8 Честные ограничения флагов

1. Только константные имена; динамические — `flag:dynamic`, вне матрицы.
2. Вердикт «мёртв/застыл» ограничен переданными конфигами — показываем покрытие окружений.
3. `targeting`/percentage-фильтры не сводятся к bool — `runtime-conditional`, без вердикта.
4. Внешние провайдеры флагов (LaunchDarkly, Azure App Configuration в рантайме) не читаются статически —
   их флаги помечаются `provider:external`, матрица недоступна, только инвентаризация код-гейтов.

---

## Часть C. Влияние на формат и приоритет

Новые виды: branch `kind:feature`; теги рёбер `service-locator`, `mediatr`, `dispatch:any`,
`di:convention`; поля `viaDi.chain`, `viaDi.key`, `viaDi.genericBinding`; файл `feature-flags.json`
(каталог §B.7). Всё — **опциональные** дополнения → minor-инкремент schemaVersion, обратная
совместимость чтения сохраняется (старые reader'ы игнорируют новые поля).

Приоритет реализации: декоратор и service-locator/IOptions — в этап 4 (часть DI). Feature-flag
анализ — лучше отдельным этапом 4.5 или ранней фазой 2 (нужен парсер конфигов + матрица, это
самостоятельный кусок). MediatR-линкер — первый плагин фазы 2 (доказывает архитектуру плагинов и
сразу окупается на enterprise-коде).
