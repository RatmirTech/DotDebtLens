# Реестр предупреждений анализа (DLW*)

Каждая нерешённая ситуация анализа — не молчаливый пропуск, а warning с кодом `DLW0NN`, попадающий
в `manifest.warnings[]` (счётчик по коду) и в `analysis.log` при `--verbosity diag`.
См. AGENTS.md §3, скилл `debtlens-cli-development`.

| Код | Название | Причина | Стадия плана |
|---|---|---|---|
| DLW001 | UnresolvedDiFactory | DI-фабрика-лямбда не сводится к единственному `new T(...)`/`return` | 4 |
| DLW002 | ProjectCompilationErrors | Проект исключён из анализа из-за диагностик уровня Error (`degraded`) | 1 |
| DLW003 | UnsupportedOrDuplicateTfm | Проект без поддерживаемого TFM или дублирующийся при multi-targeting | 1 |
| DLW004 | WorkspaceLoadFailure | `MSBuildWorkspace.WorkspaceFailed` — проект/солюшн не открылся штатно (например, не найден в .sln) | 1 |
| DLW005 | UnresolvedMinimalApiRoute | `Map{Get,Post,Put,Delete,Patch}` с нелитеральным (интерполированным/переменным) route-шаблоном — endpoint не записан в entrypoints | 5 |

Новые коды добавляются по мере реализации, начиная с DLW006, без изменения нумерации уже
выпущенных.
