# ADR-2: собственный формат CLFG vs Neo4j/GraphML vs «только SARIF»

SARIF не выражает граф потока, Neo4j требует сервер и ломает офлайн-сценарий, GraphML беден
свойствами и плохо шардится.

**Решение:** собственный JSON-LPG (CLFG, см. `skills/debtlens-clfg-format/SKILL.md`) + SARIF для
находок; опциональный экспортёр в Cypher/GraphML для тех, кто хочет крутить граф в Neo4j/Gephi —
фаза 4 (ROADMAP.md).
