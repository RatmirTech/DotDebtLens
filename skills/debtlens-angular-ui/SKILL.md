---
name: debtlens-angular-ui
description: Архитектура и правила разработки Angular-приложения DebtLens UI — worker-first обработка файлов CLFG, signals-сторы, рендер графа через Cytoscape+ELK, семантика Flow Explorer (viaDi, ветвления, фильтры, path finder), virtual-scroll таблицы Dead Code/Obsolete, перф-бюджеты, contract-тесты на golden-файлах, офлайн-инвариант. ОБЯЗАТЕЛЬНО используй этот скилл при любой задаче в репозитории debtlens-ui: новые экраны и компоненты, работа с графом или Cytoscape, web worker'ы, парсинг отчётов, таблицы, фильтры, e2e-тесты, перф-оптимизации. Применяй вместе со скиллом debtlens-clfg-format при любом чтении данных отчёта.
---

# DebtLens UI — паттерны разработки

Перед задачей: прочитай план этапа в `plans/angular-development-plan.md`. Структура данных отчёта —
в скилле `debtlens-clfg-format`; типы НЕ пишутся руками, а генерируются из схемы (`npm run sync-contract`).

## Architecture — инварианты (всегда)

1. **Worker-first.** Распаковка, парсинг, индексация, любые обходы графа (BFS, окрестности, поиск,
   агрегации, экспорт) — только в Web Worker. UI-поток никогда не итерирует полные массивы узлов/рёбер;
   он получает готовые срезы (подграф для отрисовки, страницу таблицы, агрегаты). Нарушение — блокер ревью.
2. **Офлайн.** Ни одного сетевого запроса в рантайме. CI-проверка: Playwright перехватывает network,
   список после загрузки приложения пуст. Шрифты/иконки — в бандле.
3. **Read-only.** UI не меняет код пользователя; максимум действия — «скопировать команду CLI».
4. **Формат — закон.** Типы из codegen; неизвестные kind/tag (minor-версии схемы) рендерятся
   generic-стилем, не роняют приложение; major-несовместимость — блокирующий экран.
5. **URL = состояние.** Каждый экран диплинкуется: entry, depth, фильтры, выбранные узлы — в query.
   Ссылка + файл = воспроизведённая сцена.
6. Состояние — Angular signals + computed; NgRx не используется. Один источник данных (ReportStore),
   мутаций данных нет.
7. Каждая фича — с empty-state (подсказка команды CLI) и состоянием ошибки. Белый экран недопустим.

## Worker pipeline

Протокол UI↔worker: сообщения `{ requestId, type, payload }` / ответы `{ requestId, ok, result | error }`
+ прогресс-события `{ type:'progress', shard, total }`. Обёртка `WorkerClient` возвращает Promise по
requestId; параллельные запросы допустимы. Тяжёлые результаты — чанками, Transferable (ArrayBuffer)
где возможно.

Индексы внутри worker'а:
```ts
nodesById: Map<string, Node>
edges: Edge[]                       // единый массив после слияния шардов
outEdges: Map<string, Uint32Array>  // nodeId -> индексы в edges
inEdges:  Map<string, Uint32Array>
searchIndex: Map<token, nodeId[]>   // токены имён, route'ов; нижний регистр
```
API worker'а (минимум): `load(file)`, `getSubgraph(rootId, depth, filters)`, `expand(nodeId, filters)`,
`findPaths(a, b, limits)`, `neighborhood(nodeId, dirIn, levels)`, `aggregate(kind)`,
`search(query, limit)`, `tablePage(source, filters, sort, offset, size)`, `exportCsv(source, filters)`.

Повторная загрузка файла = terminate worker + новый instance (гарантия от утечек).
Перф-бюджеты: 200 МБ распакованного → интерактивность ≤ 15 сек, heap ≤ 1.5 ГБ; синтетика 1М рёбер
в CI nightly. Деградация бюджета — блокер.

## Graph rendering — Cytoscape + ELK

- Маппинг CLFG→элементы Cytoscape — чистые функции в `core/graph-view/mapping.ts`, unit-тесты без DOM.
- Layout: cytoscape-elk, `algorithm: 'layered'`, направление RIGHT — цепочки читаются слева-направо.
  Перелайаут — только изменённой части (elk на подграфе), не всей сцены.
- Стили — по kind через классы, в одном style-файле графа; цвета из CSS-переменных темы.
- Compound-узлы: группировка по project, сворачиваемые (expand-collapse расширение или ручная замена
  на агрегат-узел).
- Предохранители: запрошенный подграф > 2 000 узлов → диалог с предупреждением и пошаговым раскрытием;
  «развернуть до листьев» всегда считает размер в worker'е ДО отрисовки.
- Производительность: canvas-рендерер (дефолт), `textureOnViewport` на больших сценах, batch-операции
  (`cy.batch`), никаких слушателей на каждый узел — делегирование на cy.

## Flow semantics — отображение предметной области

| Данные | Визуализация |
|---|---|
| edge.viaDi | пунктир, подпись lifetime; клик → панель: registration, файл:строка, alternatives |
| viaDi.conditional | оранжевый маркер на ребре, тултип с condition |
| branch (из conditions рёбер) | ромб-узел с expr; исходящие рёбра подписаны outcome |
| тег dispatch:any | серые рёбра-«веер», легенда «возможные цели (DI не разрешён)» |
| node.obsolete | перечёркнутый бейдж, message в тултипе |
| SARIF DL0001 join по nodeId | приглушённая заливка по confidence (high/medium/low) |
| тег di:unresolved | узел-заглушка с предупреждающей иконкой |

Фильтры (panel): глубина; скрыть framework-namespaces (настраиваемый список префиксов; дефолт:
System., Microsoft.); скрыть тестовые проекты; только условные пути (рёбра с conditions.length>0);
проекты; типы рёбер. Применение фильтра = новый запрос подграфа в worker (фильтрация на данных,
не скрытие элементов сцены). Path finder: выбор A/B → `findPaths` (лимиты: длина ≤ 30, путей ≤ 50) →
подсветка, затемнение остального; нет пути — явное сообщение. Хлебные крошки текущего пути под
канвасом — текстовая навигация, обязательна (a11y + большие цепочки).

Инспектор узла: сигнатура, файл:строка (моноширинно, копируемо), метрики, теги-чипы, входящие/исходящие
рёбра таблицей, действия: «сделать корнем», «копировать ID», «копировать `debtlens flow --entry "<id>"`».

## Dashboard

Все агрегации — в worker (`aggregate`): счётчики по kind, по проектам (LOC/endpoints/obsolete),
top-10 fan-in/fan-out, dead-code по confidence (если SARIF), obsolete по причинам. Каждая карточка —
ссылка с предустановленным фильтром (`/dead-code?confidence=high`). Графики — лёгкие SVG-компоненты;
не тащить тяжёлые chart-библиотеки ради 4 диаграмм.

## Tables — Dead Code, Obsolete

Общий компонент: CDK Virtual Scroll, данные постранично из worker'а (`tablePage`), сортировка и
фильтры выполняются в worker'е, UI хранит только видимую страницу. 100k строк — без фризов.
Dead Code: источник — SARIF (DL0001/DL0002) с join на узлы; колонки символ/вид/проект/confidence/
keptBy/файл:строка; «показать в графе» → neighborhood(nodeId, in, 2). Obsolete: аккордеон-группы
(причина/проект/namespace) — группировка в worker'е; счётчик живых потребителей (inEdges.length);
0 потребителей → бейдж «кандидат на удаление». Экспорт CSV/JSON — формирование в worker'е,
содержимое = ровно текущая выборка с фильтрами; snapshot-тест стабильности.

## Testing

- Unit (Vitest): парсер/валидатор, индексы, BFS/path-finder, mapping CLFG→Cytoscape, агрегаторы —
  всё чистые функции worker-кода, тестируются напрямую.
- Contract: каждый golden-файл из артефакта CLI → валидация ajv + snapshot счётчиков по kind.
  `npm run sync-contract` обновляет артефакт; nightly-прогон ловит дрейф формата.
- E2E (Playwright): сценарии load→dashboard→flow→dead-code→obsolete на golden BasicWebApi/MultiImpl/
  Branches; network-перехват для офлайн-инварианта; Playwright trace для перф-замеров.
- Перф: tools/generate-synthetic-clfg.ts (1М рёбер) + nightly бюджет-тест.

## Performance & Release

Бандл: lazy-загрузка фич-маршрутов; Cytoscape — только в чанке flow-explorer. Темы light/dark через
CSS-переменные + prefers-color-scheme. Сборка — чистая статика; релиз = GitHub Pages + архив для
внутренних сетей; футер: версия UI + поддерживаемый диапазон schemaVersion (таблица совместимости
синхронизируется с README CLI).
