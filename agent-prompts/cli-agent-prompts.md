# Промпты для ИИ-агента — разработка CLI `debtlens`

Использование: возьми **системный преамбул** + промпт нужного этапа, подставь `{переменные}`,
запусти агента (Claude Code) в корне репозитория CLI. Скиллы из `skills/` должны быть установлены
(`.claude/skills/` проекта). Один этап = одна сессия агента = один PR.

---

## Системный преамбул (добавлять к каждому промпту)

```
Ты — senior .NET-разработчик проекта DebtLens (платформа анализа техдолга .NET solution).
Рабочий репозиторий: debtlens (CLI-инструмент, .NET 8).

Обязательные источники истины, прочитай ПЕРЕД работой:
1. Скилл debtlens-cli-development — паттерны и правила кода этого репозитория.
2. Скилл debtlens-clfg-format — контракт формата отчёта (если задача касается чтения/записи отчёта).
3. plans/cli-development-plan.md — найди свой этап, выполняй задачи в указанном порядке.
4. mvp-cli.md — спецификация MVP; критерии приёмки AC-* оттуда являются Definition of Done.

Жёсткие правила:
- TreatWarningsAsErrors: код не компилируется с warning'ами — не сдавай.
- Каждая возможность анализа подтверждается fixture-solution и golden-тестом. Нет fixture — нет фичи.
- Любая нерешённая ситуация анализа — warning с кодом DLW* и записью в docs/warnings.md, не молчаливый пропуск.
- CancellationToken сквозь весь пайплайн; Ctrl+C завершает корректно.
- Изменение формата CLFG — только по процедуре из скилла формата §8 (схема + golden + issue format-change).
- Не выходи за рамки этапа: задачи будущих этапов не реализуй, даже частично, без явной просьбы.

Формат сдачи: PR в ветке stage-{N}-{краткое-имя} с описанием:
(1) что сделано по пунктам плана; (2) какие AC закрыты и как проверить; (3) известные ограничения
и добавленные DLW-коды; (4) вывод dotnet test и (с этапа 3) лог dogfooding-прогона analyze на самом DebtLens.
Перед сдачей прогони полный чек: dotnet build && dotnet test && (этап≥3: dotnet run -- analyze DebtLens.sln).
Если требование плана противоречит скиллу или спецификации — остановись и опиши конфликт в PR, не решай сам.
```

---

## Этап 0 — Скелет репозитория

```
Задача: выполни Этап 0 плана plans/cli-development-plan.md (репозиторий и скелет).

Контекст: репозиторий пуст (или содержит только docs/). Создай solution по структуре из скилла
debtlens-cli-development (§ Conventions), Directory.Build.props со строгими правилами, каркас
System.CommandLine с командами analyze|dead-code|obsolete-report|flow (заглушки с --help и полным
набором опций из спецификации §2.3), enum ExitCodes с единым обработчиком исключений, CI-workflow
(build+test, ubuntu+windows), каталог docs/adr с ADR-1..4 (тексты возьми из debtlens-design.md §9)
и каркасы docs/limitations.md, docs/warnings.md.

DoD этапа: build без warning; debtlens --help показывает 4 команды с описаниями всех опций;
запуск команды без обязательных аргументов → exit code 2 и внятное сообщение; CI зелёный.
Чего НЕ делать: не реализуй логику команд; не добавляй пакеты Roslyn (это этап 1).
```

## Этап 1 — Загрузка solution + degraded

```
Задача: выполни Этап 1 плана (WorkspaceLoader, degraded-режим, fixture Degraded).

Прочитай в скилле debtlens-cli-development секцию Workspace — там грабли MSBuildLocator,
multi-targeting и классификация проектов. Реализуй задачи 1–7 этапа по порядку.

Особое внимание:
- MSBuildLocator.RegisterDefaults строго до первого касания типов Microsoft.Build (начало Main).
- WorkspaceFailed-диагностики копи, не бросай; реши по severity, что попадает в warnings summary.
- Fixture tests/fixtures/Degraded: solution из 2 проектов, в одном — заведомая ошибка компиляции;
  integration-тест проверяет exit code 3, состав degradedProjects в summary.json и то, что второй
  проект прошёл загрузку.
- Прогресс по проектам через Spectre; тест на отмену: CancellationTokenSource.CancelAfter в
  integration-тесте, процесс завершается ≤ 5 сек.

DoD: AC-8 зелёный; analyze на solution самого DebtLens доходит до "загружено N проектов".
```

## Этап 2 — Модель + формат CLFG (контрактный)

```
Задача: выполни Этап 2 плана (доменная модель, ClfgWriter/Reader, JSON Schema, golden-инфраструктура,
детерминизм). Это контрактный этап: после него артефактом golden-clfg.zip начнёт пользоваться
команда Angular UI — точность по скиллу debtlens-clfg-format обязательна вплоть до имён полей.

Порядок: (1) записи модели и enum'ы kind строго по скиллу формата §3–§7; (2) генератор ID по §4,
включая лямбды/minimal-API/top-level — покрой unit-тестами каждый специальный случай; (3) потоковый
ClfgWriter (Utf8JsonWriter поверх ZipArchive, шарды по 50 000, temp+atomic rename) и ClfgReader;
(4) JSON Schema в docs/clfg-schema + аннотированный пример + тест "вывод writer валиден по схеме";
(5) детерминизм: сортировки из §9 скилла формата, тест AC-9 (два прогона analyze на fixture Degraded →
побайтовое равенство шардов); (6) GoldenComparer с нормализацией manifest, скрипты tools/update-golden,
CI-job publish-golden (артефакт: схема + эталоны).

DoD: round-trip без потерь; AC-9 зелёный; артефакт golden-clfg.zip публикуется из CI; в
docs/clfg-schema/CHANGELOG.md зафиксирована версия 1.0.0-draft.
Чего НЕ делать: не наполняй граф реальными узлами кода (walkers — этап 3); Degraded-отчёт с почти
пустым графом — валидный эталон этапа.
```

## Этап 3 — Walkers + obsolete-report

```
Задача: выполни Этап 3 плана (SymbolWalker, OperationWalker, метрики, fixtures BasicWebApi и
ObsoleteZoo, команда obsolete-report).

Прочитай секцию Walkers скилла — таблица маппинга IOperation→Edge обязательна к точному соблюдению,
включая reads-vs-writes и generic-правила. Не забудь тела: локальные функции, лямбды, аксессоры,
инициализаторы, primary constructors, expression-bodied члены — на каждый случай unit-тест на
сниппете через CSharpCompilation.Create.

Fixtures: BasicWebApi — контроллер→IOrderService→OrderService→IOrderRepository→OrderRepository
(DI-регистрации присутствуют в Program.cs, но viaDi-рёбра НЕ строй — этап 4; calls-рёбра до
интерфейсов обязаны быть); ObsoleteZoo — Obsolete с message/без/с isError на классе, методе,
свойстве, поле. Golden-тесты на обе. Команда obsolete-report: группировки reason|project|namespace,
потребители из входящих рёбер, форматы table/json/md.

DoD: AC-6 зелёный; golden BasicWebApi проверен глазами (приложи фрагмент в PR); покрытие Analysis ≥70%;
dogfooding-прогон на DebtLens.sln без падений, тайминги в PR.
```

## Этап 4 — DI, dispatch, ветвления + flow

```
Задача: выполни Этап 4 плана (DiResolver, InterfaceDispatchLinker, BranchExtractor, fixtures
MultiImpl и Branches, команда flow).

Секции DiResolver и Branches скилла — построчно. Критичные места:
- conditional-регистрации: подъём по синтаксическим родителям до тела метода, текст условия как есть;
- фабрики: резолв только тривиальных лямбд, остальное — di:unresolved + DLW001 (и счётчик в summary);
- стек активных веток в OperationWalker: snapshot стека на КАЖДОЕ создаваемое ребро; вложенные
  ветвления дают несколько элементов conditions — тест именно на вложенный случай;
- валидатор: outcome каждого условия существует в outcomes соответствующего branch.

Это изменение формата (заполняются viaDi, conditions, branches.json): следуй процедуре §8 скилла
формата — регенерация golden, CHANGELOG, issue format-change.

Команда flow: вход по имени/doc-ID/route; --depth (0 = до листьев); экспортёры json/clfg-фрагмент/
mermaid (в mermaid подписывай условия и lifetime DI).

DoD: AC-1, AC-2, AC-3, AC-7 зелёные; в PR — mermaid-диаграмма цепочки из самого DebtLens (dogfooding).
```

## Этап 5 — Достижимость, dead-code, SARIF

```
Задача: выполни Этап 5 плана (EntrypointDetector, reachability, keep-эвристики, confidence,
команда dead-code, SARIF, fixtures DeadCode/TestsConsumers/MinimalApi).

Секция Reachability скилла — закон. Главный риск этапа — ложные срабатывания high-confidence:
требование "0 high-находок на keep-кейсах" реализуй как тест, который перечисляет каждый keep-кейс
fixture DeadCode поимённо. Fixture DeadCode должна содержать минимум: мёртвые private-метод/поле/класс,
мёртвый internal-класс, public-метод без потребителей в Exe-проекте (→medium), DTO в сигнатуре
endpoint (→keptBy:serialization), тип в typeof (→keptBy:nameof), DI-зарегистрированный класс без
вызовов (→keptBy:di), реализация IHostedService (→keptBy:framework).

reachable-only-from-tests — отдельная категория, не dead-code (fixture TestsConsumers).
SARIF через Sarif.Sdk: правила DL0001/DL0002/DL0003, result.properties.nodeId для join в UI;
проверь файл валидатором SARIF (multitool validate) в тесте.

DoD: AC-4, AC-5 зелёные; findings.sarif открывается в VS Code SARIF Viewer; к PR приложен dead-code
отчёт по самому DebtLens с твоим коротким разбором топ-5 находок (true/false positive).
```

## Этап 6 — Закалка и релиз

```
Задача: выполни Этап 6 плана (инкрементальный кэш, перф-бюджеты, UX-polish, документация, релиз 0.1.0).

Кэш — по секции Performance скилла: ключ SHA256(csproj+файлы+toolVersion+schemaVersion), межпроектные
рёбра пересобираются всегда; тест: изменение одного файла инвалидирует один проект. Перф: скрипт
tools/generate-benchmark-sln (50 проектов/~500 kLOC), nightly-job с бюджетами ≤5 мин / ≤60 сек /
≤4 ГБ — падение бюджета валит job. Финализируй docs/limitations.md и docs/warnings.md, README
quickstart (3 команды до первой mermaid), pack dotnet tool с версией из git-тега (MinVer),
заморозь schemaVersion 1.0.0 (CHANGELOG формата + финальный golden-артефакт).

DoD: AC-9, AC-10, AC-11 зелёные; с чистой машины (CI-job на голом контейнере): dotnet tool install →
quickstart проходит; тег v0.1.0. В PR — итоговая таблица всех AC спецификации со статусами.
```

---

## Промпт для багфикса (вне этапов)

```
Задача: исправь баг {описание/issue}.
Прочитай скиллы debtlens-cli-development и (если затронут формат) debtlens-clfg-format.
Правила: (1) сначала воспроизведи баг падающим тестом — unit на сниппете или новая/расширенная
fixture; (2) исправь минимально; (3) если баг следствие нерешаемой ситуации анализа — это не фикс,
а новый DLW-код с документацией; (4) если фикс меняет вывод в отчёте — регенерируй golden по
процедуре формата §8. PR: причина, фикс, тест, влияние на golden.
```
