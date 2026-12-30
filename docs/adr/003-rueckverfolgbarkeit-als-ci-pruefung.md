# ADR 003: Rückverfolgbarkeit als Prüfung in der CI

- **Status:** angenommen
- **Datum:** 2026-12-30

## Kontext

Nach dem Vorbild von IEC 62304 soll für jede Anforderung nachvollziehbar sein, welche Tests sie belegen. Eine von Hand gepflegte Tabelle veraltet schnell, und niemand merkt es.

## Entscheid

- Jeder Test nennt seine Anforderungen selbst, als Trait (xUnit) oder im Namen (Vitest, Playwright).
- `tools/Traceability` liest `docs/anforderungen.md` und die **Resultate echter Testläufe**. Daraus entsteht `docs/rueckverfolgbarkeit.md`.
- Die CI schlägt fehl, wenn
  - eine Anforderung keinen bestandenen Test hat,
  - eine verlangte Testebene fehlt,
  - ein zugeordneter Test fehlschlägt,
  - ein Test auf eine unbekannte Anforderung verweist oder
  - die Matrix oder die Kennzahlen im README veraltet sind.
- Übersprungene Tests zählen nicht als Nachweis.
- Die Matrix enthält weder Datum noch Laufzeiten, damit sie sich nur ändert, wenn sich Anforderungen oder Tests ändern.

## Folgen

- Ein gelöschter Test fällt sofort auf, wenn er der einzige Nachweis war oder die Matrix nicht mehr stimmt.
- Nach jeder Änderung an Tests muss die Matrix mit `scripts/verify.ps1 -Update` erneuert werden.
- xUnit-Resultate werden im Format xUnit-XML geschrieben, weil das übliche TRX-Format die Traits nicht enthält.

## Grenze

Die Prüfung zeigt, dass es einen bestandenen Test **gibt**, nicht ob er die Anforderung **ausreichend** prüft. Das bleibt eine fachliche Beurteilung im Review.
