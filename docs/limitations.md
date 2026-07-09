# Известные ограничения MVP

Честный список того, что статический анализ `debtlens` не видит или упрощает в v0.1.0. Обновляется
по мере реализации этапов плана (`plans/cli-development-plan.md`); каждая строка — сознательное
решение, зафиксированное в ADR или скилле, а не забытый край.

| Ограничение | Эффект | Где документировано |
|---|---|---|
| TFM-выбор по умолчанию понимает только монекеры вида `netN.M` (net6.0+) | `netstandardX.Y`/`netcoreappX.Y`/`net48` группы без явного `--tfm` сортируются как самые младшие, а не отбрасываются | `TfmSelector.ParseNetVersion`, plan stage 1 |
| Классификация Test/Executable — эвристика по `MetadataReferences`/`OutputKind`, не по чтению `.csproj` напрямую | Нестандартные тест-раннеры (не xunit/nunit/mstest) или `Microsoft.NET.Sdk.Web`-проекты с нетипичным `OutputKind` классифицируются как Library | `ProjectClassifier`, plan stage 1 |
| Ctrl+C (SIGINT) не проверялся живым нажатием в этой сессии — только код по официальному паттерну `System.CommandLine` (`InvocationConfiguration.ProcessTerminationTimeout` + `CancellationToken`, честно прокинутый в `WorkspaceLoader`) | Требует ручной проверки человеком в интерактивном терминале перед релизом | AC-11, plan stage 1 checkpoint notes |

Ожидаемые пункты финального списка (см. `mvp-cli.md` §4, скилл `debtlens-cli-development`):
Scrutor/Autofac DI-регистрации, рефлексия, `dynamic`, source generators (частично), VB.NET не
поддерживается.
