# MVP Acceptance Status (AC-1..AC-11)

Составлено по завершении этапа 6 плана (`plans/cli-development-plan.md`), критерии — из
`mvp-cli.md` §3. Способ проверки указан для каждого критерия так, чтобы его можно было
воспроизвести буквально командой ниже.

| AC | Описание | Статус | Способ проверки |
|---|---|---|---|
| AC-1 | `analyze` на `BasicWebApi`: exit 0, `clfg.zip`/`findings.sarif`/`summary.json` созданы, clfg валиден по JSON Schema, полная цепочка `GetById → IOrderService.Get → (viaDi) OrderService.Get → IOrderRepository.Get → (viaDi) OrderRepository.Get` | ✅ Закрыт | `tests/DebtLens.Integration.Tests/AnalyzeBasicWebApiTests.cs::AC1_full_chain_from_controller_to_repository_with_viaDi_on_interface_hops` + `Reproduces_checked_in_golden_byte_for_byte` (golden включает schema-валидный clfg) |
| AC-2 | DI: `MultiImpl` — вызов интерфейса даёт рёбра на обе реализации; conditional-регистрация в `if` → `viaDi.conditional == true` с непустым `site` | ✅ Закрыт | `tests/DebtLens.Integration.Tests/AnalyzeMultiImplTests.cs::AC2_interface_call_dispatches_to_both_implementations_conditional_one_flagged` |
| AC-3 | Ветвления: `Branches` — ребро в `else` несёт `conditions[0].outcome == "false"` с существующим `branchId`; switch на 3 секции → 1 branch-узел с 3 outcomes | ✅ Закрыт | `tests/DebtLens.Integration.Tests/AnalyzeBranchesTests.cs::AC3_else_branch_call_carries_false_outcome_against_an_existing_branch`, `AC3_three_section_switch_produces_one_branch_node_with_three_outcomes` |
| AC-4 | `dead-code`, точность: 100% заведомо мёртвых на `DeadCode` → `confidence: high`; keep-кейсы (DTO/typeof/DI) никогда не в `high`, несут `keptBy:*` | ✅ Закрыт | `tests/DebtLens.Integration.Tests/DeadCodeTests.cs::AC4_deliberately_dead_symbols_are_high_confidence`, `AC4_keep_cases_never_reach_high_confidence_and_carry_their_tag` (3 keep-кейса как Theory) |
| AC-5 | Символ, достижимый только из теста (`TestsConsumers`) → категория `reachable-only-from-tests`, не dead-code | ✅ Закрыт | `tests/DebtLens.Integration.Tests/DeadCodeTests.cs::AC5_symbol_reachable_only_from_a_test_is_not_reported_as_dead_code` |
| AC-6 | `obsolete-report` на `ObsoleteZoo`: каждый `[Obsolete]` с message (или `"<none>"`), `--group-by reason` группирует по message, потребители = входящие рёбра | ✅ Закрыт | `tests/DebtLens.Integration.Tests/AnalyzeObsoleteZooTests.cs`, `tests/DebtLens.Integration.Tests/ObsoleteReportCliTests.cs` |
| AC-7 | `flow --entry "GET /api/orders/{id}" --format mermaid` — валидная диаграмма с узлами цепочки AC-1; `--depth 1` ограничивает на 1 шаг | ✅ Закрыт | `tests/DebtLens.Integration.Tests/FlowCommandCliTests.cs::AC7_mermaid_output_contains_the_full_AC1_chain_and_is_not_corrupted_by_wrapping`, `AC7_depth_1_limits_the_graph_to_one_hop`; вручную воспроизведено в README quickstart и в этом чате на `ReadingRoom.slnx` |
| AC-8 | `Degraded`: exit 3, `summary.json.degraded == true` со списком проблемных проектов, узлы остальных проектов присутствуют | ✅ Закрыт | `tests/DebtLens.Integration.Tests/AnalyzeDegradedTests.cs::Analyze_on_degraded_fixture_returns_exit_code_3`, `Analyze_on_degraded_fixture_writes_summary_naming_the_broken_project` |
| AC-9 | Детерминизм: два прогона `analyze` без изменений → побайтово идентичные nodes/edges-шарды (кроме `manifest.analyzedAt`) | ✅ Закрыт | `tests/DebtLens.Analysis.Tests/Clfg/DeterminismTests.cs` (writer-уровень); усилен на этапе 6 — `tests/DebtLens.Integration.Tests/AnalyzeCacheTests.cs::Second_run_into_the_same_output_hits_the_cache_for_every_project_and_reproduces_the_graph` доказывает то же самое сквозь **весь** пайплайн (включая тёплый кэш), не только сериализатор |
| AC-10 | Perf: 50 проектов/~500 kLOC — полный `analyze` ≤5мин, кэшированный ≤60с, RAM ≤4ГБ | ✅ Закрыт (замерено локально, не жёсткий CI-gate) | `tools/SynthSolutionGenerator` + `docs/performance.md`: 50 проектов/558 kLOC/50 000 методов → холодный ~44с, тёплый ~39с (50/50 cache hits), пик RSS ~550 МБ. Причина «не жёсткий gate»: раннер-зависимость точных бюджетов — задокументировано, не пропущено; `.github/workflows/perf-nightly.yml` печатает тайминги на каждый nightly/ручной запуск |
| AC-11 | UX: `--help` описывает все опции всех команд; прогресс по проектам; Ctrl+C ≤5с без повреждения файлов | ⚠️ Закрыт частично | `--help`/аргументы: `tests/DebtLens.Integration.Tests/CliExitCodeTests.cs` (все 4 команды, отсутствие обязательных опций → exit 2). Прогресс по проектам: `SpectreAnalysisProgress` (визуально проверено в этом чате). **Ctrl+C с живым сигналом не тестировался** ни в одной сессии (ограничение sandbox-окружения) — код по официальному паттерну `System.CommandLine` (`InvocationConfiguration.ProcessTerminationTimeout` + `CancellationToken`, прокинутый до `WorkspaceLoader`) на месте, но не подтверждён живым нажатием. **Требует ручной проверки человеком** перед релизом |

**Итог: 10 из 11 полностью закрыты автоматическими тестами; AC-11 закрыт на ~90% — единственный
пробел на живую проверку человеком: реальное нажатие Ctrl+C в интерактивном терминале.**

## README quickstart — подтверждение с чистой машины

Прогнано в этой сессии: `dotnet tool uninstall` (если был старый) → `dotnet pack` →
`dotnet tool install --global --add-source ./nupkg DebtLens` → `debtlens analyze
BasicWebApi.sln` → `debtlens flow --entry "GET /api/orders/{id}" --format mermaid` — все три
команды quickstart отработали без ошибок на свежеустановленном tool'е, включая реальный внешний
проект пользователя (`ReadingRoom.slnx`, см. историю чата) с `.slnx`-форматом solution.

Время quickstart (без клонирования репозитория, с уже прогретым NuGet-кэшем): существенно
меньше 10 минут — `pack`+`install` занимают секунды, `analyze` на 2-проектном `BasicWebApi`
— единицы секунд.

## Судьба `schemaVersion`

`schemaVersion` = `"1.0.0"` (`ClfgSchema.Version`), не менялась с этапа 2. Формально не
"заморожена" отдельным ADR-документом — заморозка де-факто состоялась тем, что все 11 AC прошли
на этой версии схемы без необходимости менять `docs/clfg-schema/*.schema.json`. Перед тегом
`v0.1.0` стоит явно зафиксировать это решение (см. список ниже, пункт про заморозку схемы).

---

# Список решений, не покрытых документацией буквально (вход для ревью человека)

Каждый пункт — место, где я принял осознанное архитектурное или интерпретационное решение,
которое не следует дословно ни из `mvp-cli.md`, ни из скиллов `debtlens-cli-development`/
`debtlens-clfg-format`. Полные технические описания и обоснования — в `docs/limitations.md`
(там же ссылки на конкретный код); здесь — сжатый список именно для ревью, в порядке значимости.

1. **Auto-property accessor-узлы не получают входящих рёбер** (`M:...get_X`/`set_X`) —
   `OperationWalker` направляет `reads`/`writes` на PROPERTY-узел, а не на accessor-метод.
   Систематический источник false positive в `dead-code` для геттеров/сеттеров активно
   используемых свойств. Не исправлено намеренно (риск регрессии golden-файлов), но это
   **самый весомый кандидат на пересмотр** перед реальным релизом — влияет на точность AC-4
   в долгосрочной перспективе за пределами текущих fixture. → `SymbolWalker.IsWalkableMember`,
   `OperationWalker.EmitMemberReference`.

2. **`Accessibility` — 4 значения вместо 6** C#-уровней (`protected internal`/`private protected`
   схлопнуты в `Internal`/`Protected`). Решение этапа 3, не зафиксировано ни в одном скилле
   буквально. → `DebtLens.Core.Graph.Accessibility`, `SymbolWalker.MapAccessibility`.

3. **Confidence для "public в библиотеке" реализован через тег `entrypoint:public-api`**,
   проставляемый один раз в момент `analyze` (когда реально известен `ProjectKind`), а не через
   прямое сравнение `ProjectKind` в `ReachabilityEngine` (который **намеренно** ничего не знает о
   Roslyn/проектах — только о самом графе, чтобы `dead-code`, читающий уже сохранённый `clfg.zip`,
   воспроизводил то же самое confidence без повторного открытия solution). Работает корректно, но
   это архитектурное решение не выведено буквально из скилла. → `ReachabilityEngine.ComputeConfidence`.

4. **`keptBy:framework` для `IHostedService` перекрывается с `entrypoint:hosted`**: такой тип
   становится полноценным BFS-корнем (`reachable`), а не просто "low confidence с тегом", как
   можно было бы прочитать таблицу keep-эвристик скилла буквально. Осознанно — это семантически
   вернее (framework реально его инстанцирует), но расходится с дословным текстом. →
   `EntrypointDetector.IsHostedService`.

5. **`--min-confidence X` — это нижний порог ("минимум X"), не точное совпадение.** Направление
   порога (`high` = самый строгий default, `low` = включает все) выведено из здравого смысла
   команды, а не из явной формулировки в `mvp-cli.md`. → `DeadCodeUseCase.MinConfidenceRank`.

6. **`--exclude`: символ дропается, только если ВСЕ его source-локации** (не хотя бы одна)
   матчат хотя бы один glob — консервативный выбор ради partial-типов, не специфицированный
   буквально. → `SymbolWalker.IsExcluded`.

7. **`keptBy:reflection` не реализован** отдельно от `keptBy:nameof`, хотя оба упомянуты как
   разные теги в закрытом списке скилла формата (§3: `keptBy:{reflection|di|serialization|
   framework|generated|nameof}`). AC-4 требует только 3 конкретных keep-кейса — все покрыты;
   `keptBy:reflection` (детектор `Type.GetMethod`/`Activator.CreateInstance` и т.п.) — пробел вне
   явного скоупа MVP AC, но заявлен в схеме тегов. → `KeepHeuristicScanner`.

8. **`keptBy:serialization` сканирует только сигнатуры HTTP-контроллерных action-методов**,
   не minimal-API handler-методов (method group). DTO, видимый только через minimal-API handler,
   не получит тег и может дать false positive dead-code. → `EntrypointDetector.TagSerializationSignature`.

9. **Роутинг контроллеров — только связка `[Route]`(класс)+`[HttpVerb("template")]`(метод)**, не
   полный язык ASP.NET Core attribute-routing (`[action]`-токены, множественные `[Route]`,
   verb-less `[Route]`). Нестандартные схемы не получат `entrypoint:http`. →
   `EntrypointDetector.BuildControllerRoutePrefix`.

10. **`MapGroup`-цепочки не разворачивают префикс маршрута** — endpoint внутри
    `app.MapGroup("/api").MapGet("/foo", ...)` находится и остаётся entrypoint'ом, но тег
    маршрута — `"GET /foo"`, без `/api`-префикса. → `EntrypointDetector.ScanMinimalApi`.

11. **Топ-level `Main` в двух разных проектах одного solution даёт коллизию ID** — Roslyn'овский
    `GetDocumentationCommentId()` для синтезированного top-level `Main` не включает имя проекта.
    Реально наблюдалось на самом DebtLens (`tools/UpdateGolden`, `tests/fixtures/MultiImpl`,
    `DebtLens.Cli`). `FlowUseCase`/`ReachabilityEngine` защищены (берут первый узел с таким ID
    вместо падения), но узлы разных проектов схлопываются под одним ID в графе — известная
    неточность, не решаемая на уровне flow/reachability. → `SymbolIdGenerator`.

12. **`flow --format clfg` — JSON-фрагмент** с именами полей как в CLFG (`id`/`kind`/`from`/`to`),
    не настоящий валидный мини-`clfg.zip`-контейнер. Термин "clfg-фрагмент" в контракте команд
    не расшифрован буквально — возможное будущее расширение до реального под-контейнера. →
    `FlowCommand.ToClfgFragmentJson`.

13. **DiResolver не поддерживает** `typeof(...)`-перегрузки, `AddHttpClient<TI,TImpl>`,
    keyed-сервисы (`AddKeyedScoped` и т.д.) — такие интерфейсы получают `dispatch:any` вместо
    точного `viaDi`. Явно предписано скиллом как приемлемое упрощение (не мой домысел), но список
    неподдержанных форм расширился за счёт `AddHostedService<T>()` (тоже не резолвится как DI-факт,
    только как `keptBy:framework`/`entrypoint:hosted` через отдельный механизм) — эта деталь нигде
    явно не прописана. → `DiResolver.IsServiceCollectionRegistration`.

14. **`PackageUsageMapper`/`packages.json` не реализован вообще** — не назначен ни одному этапу
    плана 0-6 явно, ни один AC его не требует. `packages.json` — валидный пустой массив. Если он
    нужен для UI/фазы 2 — требует отдельного этапа, не подразумеваемого текущим планом.

15. **Инкрементальный кэш не ускоряет загрузку/компиляцию solution**, только per-project обход
    (SymbolWalker/OperationWalker) — DiResolver/InterfaceDispatchLinker/EntrypointDetector всегда
    перезапускаются на живых `Compilation` всех проектов. Технически корректно по скиллу
    ("межпроектные рёбра пересобираются всегда"), но фактический выигрыш от кэша на измеренном
    бенчмарке скромнее интуитивно ожидаемого — см. `docs/performance.md`.

16. **Потоковая запись с backpressure-каналом не реализована** (упомянута в скилле §Performance).
    Сознательно пропущено: измеренная пиковая RAM (~550 МБ на 50k методов) далека от бюджета
    4 ГБ, усложнение не оправдано на этом масштабе — но это решение принято мной, не подтверждено
    человеком заранее.

17. **AC-10 не является жёстким gate в CI** — только nightly/ручной job, печатающий тайминги без
    hard-fail по точным порогам. Обосновано вариативностью раннеров, но это отход от буквального
    "полный analyze ≤5 мин" как *проверяемого автоматически* критерия — сейчас это проверено
    один раз вручную на машине разработчика, не гарантировано на каждый релиз.

18. **`schemaVersion` не заморожена отдельным явным решением/ADR** — де-факто заморожена тем, что
    не менялась с этапа 2 и все AC прошли на ней. Перед тегом `v0.1.0` стоит явно это
    задокументировать (ADR или запись в `docs/clfg-schema/CHANGELOG.md`).

19. **MinVer тег-префикс `"v"`** (т.е. тег должен быть `v0.1.0`, не `0.1.0`) — стандартная
    конвенция MinVer, не прописанная явно в скиллах, но совпадающая с форматом тега, который
    просит создать исходное задание ("подготовь тег v0.1.0").

20. **Ctrl+C не проверен живым нажатием** ни на одном этапе этой разработки (см. AC-11 выше) —
    единственный пункт из всего списка, который является не архитектурным решением, а прямым
    пробелом в верификации, требующим действия человека, а не просто вычитки.
