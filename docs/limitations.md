# Известные ограничения MVP

Честный список того, что статический анализ `debtlens` не видит или упрощает в v0.1.0. Обновляется
по мере реализации этапов плана (`plans/cli-development-plan.md`); каждая строка — сознательное
решение, зафиксированное в ADR или скилле, а не забытый край.

| Ограничение | Эффект | Где документировано |
|---|---|---|
| TFM-выбор по умолчанию понимает только монекеры вида `netN.M` (net6.0+) | `netstandardX.Y`/`netcoreappX.Y`/`net48` группы без явного `--tfm` сортируются как самые младшие, а не отбрасываются | `TfmSelector.ParseNetVersion`, plan stage 1 |
| Классификация Test/Executable — эвристика по `MetadataReferences`/`OutputKind`, не по чтению `.csproj` напрямую | Нестандартные тест-раннеры (не xunit/nunit/mstest) или `Microsoft.NET.Sdk.Web`-проекты с нетипичным `OutputKind` классифицируются как Library | `ProjectClassifier`, plan stage 1 |
| Ctrl+C (SIGINT) не проверялся живым нажатием в этой сессии — только код по официальному паттерну `System.CommandLine` (`InvocationConfiguration.ProcessTerminationTimeout` + `CancellationToken`, честно прокинутый в `WorkspaceLoader`) | Требует ручной проверки человеком в интерактивном терминале перед релизом | AC-11, plan stage 1 checkpoint notes |
| `accessibility` в CLFG — закрытый список из 4 значений (`public\|internal\|protected\|private`), у C# их больше (`protected internal`, `private protected`) | Маппинг `ISymbol.DeclaredAccessibility → 4 значения` — решение этапа 3 (Walkers), не зафиксировано ни в одном скилле буквально; см. итоговый список решений для ревью человека | `DebtLens.Core.Graph.Accessibility`, plan stage 2/3 |
| Golden-артефакт (`tests/golden/basic-web-api.clfg.zip`) построен на вручную собранном графе (по образцу из скилла формата), а не на реальном прогоне `analyze` | С этапа 3 рядом появились fixture-derived golden'ы (`tests/golden/fixtures/BasicWebApi.clfg.zip`, `ObsoleteZoo.clfg.zip`) из реального прогона; ручной sample остаётся для схема-валидации | `tools/UpdateGolden`, `docs/clfg-schema/CHANGELOG.md`, plan stage 2/3 |
| `--exclude` (glob-исключения файлов) принимается CLI, но не применяется walker'ами | Опция не влияет на граф; ни один AC этапов 0-3 её не проверяет — честно отложено, не реализовано «наполовину» | `AnalyzeRequest.ExcludeGlobs`, plan stage 3 |
| Лямбды/локальные функции не получают собственных узлов графа; их вызовы/чтения/записи атрибутируются containing-методу | Стек условий (`conditions[]`) и путь `M:{method}#lambda{N}` из скилла §4 пока не используются для построения узлов — только зарезервированы для minimal-API handler'ов (этап 5) | `OperationWalker`, plan stage 3 |
| `PackageUsageMapper` (граф `usesPackage`, `packages.json`) не реализован | Ни в одном пункте плана 0-6 явно не назначен конкретному этапу; ни один AC его не проверяет — `packages.json` пишется как пустой валидный массив | `GraphBuilder`, plan stage 3, human-review list |
| Топ-level `Main` получает реальный Roslyn `GetDocumentationCommentId()` (`M:Program.{Main}$(System.String[])`), а не буквальный текст скилла §4 (`M:Program.<Main>$`) | Собственный ID стабилен и детерминирован (это первично), но отличается от иллюстративного примера в скилле; резервный `SymbolIdGenerator.TopLevelMainId` не используется, т.к. Roslyn всегда возвращает валидный ID | `SymbolIdGenerator`, plan stage 3 |

Ожидаемые пункты финального списка (см. `mvp-cli.md` §4, скилл `debtlens-cli-development`):
Scrutor/Autofac DI-регистрации, рефлексия, `dynamic`, source generators (частично), VB.NET не
поддерживается.
