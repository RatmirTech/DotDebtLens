# ADR-4: мутации только через CLI

GUI в браузере не имеет надёжного доступа к ФС и git; правки из двух мест порождают расхождения.

**Решение:** все изменения — `debtlens apply changeset.json`, ревьюемо, воспроизводимо, дружит с CI
и pre-commit. MVP (текущая фаза) не реализует мутации вообще — CLI строго read-only и офлайн
(см. `docs/mvp-debt-scope.md` §4); `obsolete-cascade`/`apply` появляются в фазе 2 (ROADMAP.md).
