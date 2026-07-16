# DebtLens

Статический анализ технического долга для .NET 8+ solution: недостижимый код с уверенностью,
инвентаризация `[Obsolete]`, и цепочки выполнения от любого endpoint'а до листьев — одной командой,
без сборки бэкенда и без отправки кода куда-либо (офлайн, read-only).

## Быстрый старт

```bash
# 1. Установить как dotnet tool (см. "Установка" ниже, если ещё не опубликован на NuGet)
dotnet tool install --global DebtLens

# 2. Проанализировать своё solution — создаст ./.debtlens/{clfg.zip, findings.sarif, summary.json}
debtlens analyze YourSolution.sln

# 3. Посмотреть цепочку выполнения от конкретного endpoint'а в виде mermaid-диаграммы
debtlens flow --entry "GET /api/orders/{id}" --format mermaid
```

Дальше:

```bash
debtlens dead-code                              # недостижимый код: confidence high/medium/low, причины "почему жив"
debtlens obsolete-report                        # инвентаризация [Obsolete] с потребителями
debtlens package-impact --package <Id>          # кто использует пакет + послойный план удаления
debtlens exclusive --roots <id1,id2,...>        # что освободится, если удалить именно эти entrypoint'ы
debtlens diff old.clfg.zip new.clfg.zip         # дельта узлов/рёбер/dead-code между двумя отчётами
debtlens satd                                   # TODO/FIXME/HACK-комментарии, привязанные к символам
debtlens obsolete-cascade --root <id> --reason "..."  # changeset.json: что пометить [Obsolete] вместе с root (только dry-run)
debtlens apply changeset.json                   # превью changeset'а (только dry-run — файлы не меняются)
debtlens ai-report --changeset changeset.json   # самодостаточный контекст изменения для агента/тикета
debtlens gate --policy policy.json --sarif banned.sarif  # CI-гейт: пороги + ratchet-baseline + banned-пакеты (grace period), exit code 1 при провале
debtlens import-usage usage.json                # RPS-экспорт → runtime-evidence на HTTP entrypoint'ах
debtlens merge-annotations annotations.json     # ручные пометки (stale-candidate и т.п.) → manual-evidence
debtlens stale                                  # DL0006: изолирован ∧ 0 трафика ∧ подтверждён вручную
debtlens feature-flags                          # фича-флаги: verdict undefined/constant/active-toggle
debtlens rates set delete-symbol 0.25 0.5 1.5   # три точки (o/m/p) часов на единицу категории
debtlens estimate --scope changeset.json --rates rates.json --capacity "3,32"  # Monte Carlo: P50/P80 часов и недель
debtlens calibrate actuals.csv --rates rates.json  # пересчёт rates по факту + отчёт MMRE/P80-покрытие
debtlens interest --node <id> --principal-hours 10  # churn-прокси интереса долга + окупаемость в неделях
debtlens convert old.clfg.zip new.clfg.zip      # миграция CLFG 1.x → 2.0 (assembly-квалифицированные ID)
debtlens analyze --help                         # полный список опций каждой команды: --help на любой команде
```

### debtlens-mcp — локальный MCP-сервер для агентов

```bash
dotnet tool install --global DebtLens.Mcp
debtlens-mcp   # stdio-транспорт; подключить как локальный MCP-сервер в настройках вашего агента
```

Инструменты: `get_change_set`, `get_flow`, `get_consumers`, `get_migration_plan`, `get_context_pack`,
`verify_change_set` — все читают только локальный `clfg.zip`/`changeset.json`, ни один не открывает
Roslyn Workspace и не делает сетевых запросов.

### Установка из исходников (пока нет публикации на NuGet)

```bash
git clone https://github.com/RatmirTech/DotDebtLens.git
cd DotDebtLens
dotnet pack src/DebtLens.Cli -c Release -o ./nupkg
dotnet tool install --global --add-source ./nupkg DebtLens
```

(Версия пакета вычисляется MinVer из git-тега: на коммите с тегом `v0.1.0` получится `0.1.0`; без
тега — предрелизная версия вида `0.0.0-alpha.0.N+<sha>`, `dotnet tool install` подхватит её сама.
Чтобы явно задать версию для теста, добавьте к `pack` флаг `-p:MinVerVersionOverride=0.1.0` и к
`install` — `--version 0.1.0`.)

Если `debtlens` не находится после установки — добавьте `~/.dotnet/tools` в `PATH` (однократно,
обычно уже делает сам `dotnet tool install`, подсказывая нужную строку).

### Требования

.NET 8 SDK для сборки/установки самого `debtlens`; анализируемое solution — .NET 8+ (см.
`docs/limitations.md` по частичной поддержке multi-targeting).

### Известные ограничения

Полный честный список — `docs/limitations.md`. Коротко: Autofac DI-регистрации, открытые
generic-типы в DI, рефлексия за пределами `typeof`/`nameof`, `dynamic`, source generators
(частично), VB.NET — не поддерживаются; такие места дают более широкий (`dispatch:cha`/`dispatch:any`)
или менее точный граф, никогда не приводят к тихому пропуску без warning'а (`DLW0NN`, см.
`docs/warnings.md`). Scrutor-декораторы поддержаны для одиночной регистрации (train 0.2).

---

# Пакет разработки MVP (контекст для агентов)

Ниже — контекст, в котором строился этот репозиторий: планы разработки по шагам, скиллы (рабочие
инструкции для агентов), документация проекта и готовые промпты. Актуален для тех, кто продолжает
или ревьюит разработку самого CLI, не для конечного пользователя `debtlens`.

```
debtlens-mvp-package/
├── README.md                          ← вы здесь: обзор проекта и как всё работает
├── plans/
│   ├── cli-development-plan.md        ← детальный план разработки CLI (этапы 0–6)
│   └── angular-development-plan.md    ← детальный план разработки Angular UI (этапы 0–6)
├── skills/                            ← скиллы для агентов (подключаются в Claude Code / Cowork)
│   ├── debtlens-clfg-format/          ← КОНТРАКТ: формат CLFG v1 (общий для обеих команд)
│   ├── debtlens-cli-development/      ← паттерны Roslyn-анализа и правила кода CLI
│   └── debtlens-angular-ui/           ← архитектура и правила кода UI
└── agent-prompts/
    ├── cli-agent-prompts.md           ← промпты агенту по каждому этапу CLI-плана
    └── angular-agent-prompts.md       ← промпты агенту по каждому этапу UI-плана
```

---

## 1. Что строим (в одном абзаце)

**DebtLens** — платформа анализа технического долга для .NET 8+ solution. CLI-инструмент (`debtlens`,
dotnet tool) однократно анализирует `.sln` через Roslyn и сохраняет результат в открытый файловый формат
**CLFG v1** (Code-Level Flow Graph: узлы = типы/методы/поля/endpoints, рёбра = вызовы/чтения/DI) плюс
**SARIF** с находками. Angular SPA загружает этот файл локально (офлайн, без бэкенда) и даёт четыре
представления: дашборд состояния системы, Flow Explorer (интерактивные цепочки выполнения от endpoint
до листьев с ветвлениями и DI), Dead Code и Obsolete-инвентаризация. GUI ничего не меняет в коде —
все будущие мутации идут только через CLI.

## 2. Как это работает (сценарий пользователя)

1. `dotnet tool install -g debtlens`
2. `debtlens analyze ./Shop.sln` → каталог `./.debtlens/` с `clfg.zip`, `findings.sarif`, `summary.json`
3. Открыть DebtLens UI (статическая страница), перетащить `clfg.zip`
4. Дашборд: сколько мёртвого кода, сколько Obsolete, состояние проектов
5. Flow Explorer: ввести `GET /api/orders/{id}` → увидеть всю цепочку до репозитория,
   включая DI-резолюции и условия ветвлений
6. Dead Code: отфильтровать `confidence: high` → экспортировать список → завести задачи
7. В терминале: `debtlens dead-code`, `debtlens obsolete-report`, `debtlens flow --format mermaid` —
   то же без GUI, для CI и скриптов

## 3. Архитектурные инварианты (нарушать нельзя)

| # | Инвариант | Почему |
|---|---|---|
| I-1 | Контракт между CLI и UI — **только** файлы CLFG + SARIF. Никаких общих библиотек кода. | независимая разработка двух репозиториев |
| I-2 | UI — read-only и офлайн: ни одного исходящего сетевого запроса при работе с файлом | приватность кода клиента |
| I-3 | Все мутации кода — только через CLI с `--dry-run` и changeset (фаза 2) | воспроизводимость, ревью |
| I-4 | Отчёт детерминирован: один вход → побайтово одинаковые nodes/edges | diff, CI quality gates |
| I-5 | ID узлов — Roslyn Documentation Comment ID (`M:`, `T:`, `F:`…) | стабильность между запусками |
| I-6 | «Мёртвый» код всегда несёт `confidence` (high/medium/low) и теги `keptBy:*` | доверие: ложный «мёртвый DTO» убивает продукт |
| I-7 | `schemaVersion` по semver; major-инкремент ломающих изменений; UI валидирует на входе | эволюция формата без боли |
| I-8 | CLI выживает на «грязных» solution: проекты с ошибками → degraded-отчёт, exit code 3 | реальные enterprise-репозитории |

## 4. Контракт между командами: golden-файлы

CLI-репозиторий содержит fixture-solution (`BasicWebApi`, `MultiImpl`, `Branches`, `DeadCode`,
`ObsoleteZoo`, `MinimalApi`, `TestsConsumers`, `Degraded`). На каждый релиз CI публикует артефакт
`golden-clfg.zip` — эталонные отчёты по всем fixtures + JSON Schema формата. UI-репозиторий
подтягивает этот артефакт и гоняет на нём contract-тесты на каждый PR.

Правило процесса: **изменение формата = PR в схему + регенерация golden-файлов + зелёные
contract-тесты UI**. Кто меняет схему — тот и чинит обе стороны.

## 5. Порядок работ и зависимости команд

```
CLI:    [0 скелет] → [1 загрузка sln] → [2 модель+формат] → [3 walkers] → [4 DI+ветки] → [5 dead-code] → [6 закалка]
                                            │ публикует schema + golden v0
UI:                      [0 каркас] ───────┴→ [1 загрузка+worker] → [2 дашборд] → [3 flow v1] → [4 flow v2] → [5 таблицы] → [6 закалка]
```

UI стартует после CLI-этапа 2 (схема и первые golden-файлы). Дальше команды идут параллельно;
синхронизация — только через golden-артефакт. Подробные планы: `plans/`.

## 6. Как пользоваться скиллами и промптами

1. Скопируйте папки из `skills/` в каталог скиллов вашего агента
   (Claude Code: `~/.claude/skills/` или `.claude/skills/` проекта; Cowork — через настройки).
2. Откройте `agent-prompts/cli-agent-prompts.md`, возьмите **системный преамбул** + промпт нужного
   этапа, подставьте переменные в `{фигурных скобках}` и запустите агента в репозитории.
3. Каждый промпт явно указывает, какие скиллы прочитать перед работой, и содержит Definition of Done,
   совпадающий с критериями приёмки из планов. Агент не должен закрывать этап без зелёного DoD.
4. После каждого этапа — человеческое ревью PR. Промпты требуют от агента оформлять работу как PR
   с описанием по шаблону.

## 7. Глоссарий

- **CLFG** — Code-Level Flow Graph, собственный формат отчёта (zip из JSON-шардов).
- **Узел (Node)** — сущность кода: project, type, method, property, field, endpoint, package…
- **Ребро (Edge)** — связь: calls, reads, writes, implements, injects (viaDi), registers, references, tests, usesPackage.
- **Branch** — точка ветвления (if/switch) с исходами; рёбра ссылаются на неё через conditions.
- **Entrypoint** — корень достижимости: HTTP endpoint, Main, hosted service, тест, public API библиотеки.
- **Keep-эвристика** — правило «символ выглядит мёртвым, но жив» (typeof, DI, сериализация); даёт тег `keptBy:*`.
- **Golden-файл** — эталонный CLFG по fixture, замороженный в CI; основа contract-тестов.
- **Degraded** — отчёт, собранный при частично некомпилирующемся solution.

## 8. Что дальше (после MVP, для контекста агентов)

Пост-MVP CLI-трейны 0.2–1.0 реализованы (полный статус — `docs/post-mvp-0.5-status.md` и
`docs/post-mvp-1.0-status.md`): достоверность/пакеты, мутации/CI, evidence/фича-флаги,
оценка/калибровка, и CLFG 2.0 + `convert` + SDK extension points + managed banned-libraries policy.
Вне скоупа CLI сознательно: бэкенд-API, история отчётов между запусками, Jira-интеграция — отдельный
деплоящийся сервис, а не расширение CLI-инструмента (см. `docs/limitations.md`).
