---
name: debtlens-clfg-format
description: Контракт формата CLFG v1 (Code-Level Flow Graph) проекта DebtLens — структура zip-отчёта, виды узлов и рёбер, правила стабильных ID, ветвления, шардинг, версионирование схемы, golden-файлы и SARIF. ОБЯЗАТЕЛЬНО используй этот скилл при любой работе с файлами .clfg/clfg.zip, при написании writer/reader формата в CLI, парсера/индексатора в Angular UI, при добавлении новых видов узлов или рёбер, при изменении JSON Schema, при создании или регенерации golden-файлов, и вообще всегда, когда код читает или пишет отчёт DebtLens.
---

# CLFG v1 — контракт формата

Это единственный интерфейс между CLI и UI. Любое отклонение от этого документа = баг.
Изменение формата без процедуры из §8 запрещено.

## 1. Контейнер

`clfg.zip` (расширение файла может быть `.clfg`) — zip без шифрования:

```
manifest.json        # метаданные, версия схемы, счётчики шардов
nodes-000.json       # шарды узлов, по 50 000 записей, нумерация с 000
nodes-001.json
edges-000.json       # шарды рёбер, по 50 000 записей
branches.json        # все ветвления
entrypoints.json     # точки входа
packages.json        # NuGet-пакеты и их использования
```

Рядом с zip (не внутри): `findings.sarif` (SARIF 2.1), `summary.json` (человеко-сводка).

## 2. manifest.json

```jsonc
{
  "schemaVersion": "1.0.0",          // semver, см. §8
  "toolVersion": "0.1.0",
  "solution": "Shop.sln",
  "tfm": "net8.0",
  "analyzedAt": "2026-06-10T12:00:00Z",   // ЕДИНСТВЕННОЕ недетерминированное поле
  "commit": "abc123",                 // git HEAD, опционально
  "degraded": false,
  "degradedProjects": [],             // имена проектов с ошибками компиляции
  "options": { "includeTests": true, "snippets": false },
  "counts": { "nodes": 12345, "edges": 45678, "branches": 901,
              "nodeShards": 1, "edgeShards": 1 },
  "warnings": [ { "code": "DLW001", "count": 3 } ]
}
```

## 3. Узлы (Node)

```jsonc
{
  "id": "M:Shop.Api.OrdersController.GetById(System.Guid)",
  "kind": "method",
  "name": "GetById",
  "declaringType": "T:Shop.Api.OrdersController",   // null для типов и проектов
  "project": "Shop.Api",
  "locations": [ { "file": "Controllers/OrdersController.cs", "line": 42 } ],
  "tags": ["entrypoint:http", "http:GET /api/orders/{id}"],
  "obsolete": { "isObsolete": false },               // или { isObsolete, message, isError }
  "metrics": { "loc": 18, "cyclomatic": 4 },         // только method/property
  "accessibility": "public",                         // public|internal|protected|private
  "snippet": null                                    // строка кода только при --snippets
}
```

**kind узлов (закрытый список v1):** `project`, `namespace`, `type`, `method`, `property`, `field`,
`endpoint`, `package`, `branch-stub` зарезервирован — НЕ использовать (ветвления живут в branches.json).
Новый kind = minor-инкремент схемы (§8).

**Правила:** `locations` — массив (partial-типы имеют несколько); пути файлов — относительные от
каталога solution, разделитель `/`; теги — строки `prefix:value`, известные префиксы:
`entrypoint:{http|main|hosted|test|public-api}`, `http:{VERB route}`, `keptBy:{reflection|di|serialization|framework|generated|nameof}`,
`dispatch:any`, `di:unresolved`, `delegate`.

## 4. Стабильные ID (критично для diff)

База — Roslyn `GetDocumentationCommentId()`: `T:`, `M:`, `P:`, `F:`, `N:`. Дополнения для безымянных:

- лямбда / локальная функция: `M:{containingMethodId}#lambda{N}` / `#local:{name}`, N — порядковый номер в теле (по позиции, стабилен при неизменном файле);
- minimal-API handler-лямбда: `M:Program#endpoint:{VERB}:{route}`;
- top-level statements: `M:Program.<Main>$`;
- проект: `PRJ:{ProjectName}`; пакет: `PKG:{PackageId}`;
- ветвление: `B:{methodId}#{N}` — N-я точка ветвления метода в порядке исходного кода.

Запрещено включать в ID: пути файлов, номера строк, хэши содержимого.

## 5. Рёбра (Edge)

```jsonc
{
  "from": "M:...GetById(System.Guid)",
  "to":   "M:Shop.Core.IOrderService.Get(System.Guid)",
  "kind": "calls",
  "site": { "file": "Controllers/OrdersController.cs", "line": 47 },
  "conditions": [ { "branchId": "B:...#1", "outcome": "true" } ],   // [] если безусловно
  "viaDi": null,
  "tags": []
}
```

**kind рёбер (закрытый список v1):** `calls`, `reads`, `writes`, `references`, `implements`,
`inherits`, `overrides`, `injects` (поле/ctor-параметр получает зависимость), `registers`
(место регистрации DI → реализация), `tests` (тестовый метод → тестируемый символ),
`usesPackage` (символ → PKG-узел), `configures` (символ → configKey, v1: зарезервировано).

**viaDi** (только на рёбрах calls интерфейс→реализация):

```jsonc
"viaDi": {
  "registration": "AddScoped<IOrderService, OrderService>",
  "site": { "file": "Program.cs", "line": 31 },
  "lifetime": "Scoped",            // Singleton|Scoped|Transient|Keyed:{key}
  "conditional": false,
  "condition": null,                // текст выражения, если conditional
  "alternatives": []                // ID других зарегистрированных реализаций
}
```

**Семантика reads/writes:** присваивание/`ref`/`out` → writes, иначе reads; compound-присваивание → оба ребра.

## 6. Ветвления (branches.json) и conditions

```jsonc
{ "id": "B:M:...GetById(System.Guid)#1",
  "method": "M:...GetById(System.Guid)",
  "kind": "if",                     // if|switch|ternary|pattern|try
  "expr": "id != Guid.Empty",       // исходный текст условия, обрезка до 200 символов
  "location": { "file": "...", "line": 45 },
  "outcomes": ["true", "false"] }   // switch: ["case 0","case 1","default"]; try: ["normal","catch"]
```

Ребро несёт МНОЖЕСТВО условий пути (вложенные ветвления → несколько элементов conditions).
Outcome ребра обязан существовать в `outcomes` соответствующего branch — это проверяет валидатор.

## 7. entrypoints.json, packages.json, SARIF

```jsonc
// entrypoints.json
{ "node": "M:...GetById(System.Guid)", "kind": "http", "route": "GET /api/orders/{id}" }
// kind: http|main|hosted|test|public-api

// packages.json
{ "id": "Newtonsoft.Json", "version": "13.0.3", "transitive": false,
  "projects": ["Shop.Core"], "usageCount": 17 }   // рёбра usesPackage — в edges
```

SARIF 2.1, правила MVP: `DL0001` DeadCode (properties: confidence, keptBy), `DL0002`
ReachableOnlyFromTests, `DL0003` ObsoleteWithConsumers. `result.locations[0]` указывает на
file+line узла; `result.properties.nodeId` — связка с графом (UI делает join по нему).

## 8. Версионирование и эволюция

- `schemaVersion` semver. **Major** — удаление/переименование полей, изменение семантики ID,
  смена контейнера. **Minor** — новые опциональные поля, новые kind/tag-значения. **Patch** — докуменация.
- Reader'ы обязаны: отвергать неизвестный major; принимать неизвестные minor, игнорируя
  неизвестные поля и рендеря неизвестные kind generic-образом.
- Процедура изменения: PR в JSON Schema (`docs/clfg-schema/`) → регенерация golden-файлов
  (`tools/update-golden`) → issue с меткой `format-change` в репозитории UI → зелёные contract-тесты
  обеих сторон. Менять формат «попутно» в PR с другой фичей запрещено.

## 9. Детерминизм (обязанность writer'а)

Сортировка: узлы по `id` (ordinal); рёбра по (`from`,`to`,`kind`,`site.file`,`site.line`); branches по `id`.
JSON: UTF-8 без BOM, без отступов, инвариантная культура, `\n` не нормализуется (его нет).
Единственное недетерминированное поле — `manifest.analyzedAt`. Тест детерминизма сравнивает шарды побайтово.

## 10. Golden-файлы

Эталонные отчёты по fixtures CLI публикуются CI-артефактом `golden-clfg.zip` вместе со схемой.
Сравнение через нормализатор (исключает `analyzedAt`, `toolVersion`, `commit`). Регенерация —
только осознанно, скриптом, с ревью diff'а эталонов как кода. UI-репозиторий гоняет на golden-файлах
contract-тесты: валидация схемой + snapshot счётчиков по kind.

## 11. Чек-лист перед коммитом кода, трогающего формат

1. Схема в `docs/clfg-schema/` обновлена и пример валиден?
2. Golden-файлы регенерированы, diff осмыслен и проверен глазами?
3. Тест детерминизма зелёный?
4. Round-trip writer→reader без потерь?
5. Если новое поле/kind — minor-инкремент schemaVersion и запись в CHANGELOG формата?
6. Issue `format-change` создано для UI-команды?
