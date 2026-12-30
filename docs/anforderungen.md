# Anforderungen

Diese Liste legt fest, was die Software können muss. Sie entsteht vor dem Code. Das Projekt orientiert sich an IEC 62304, ist aber **nicht konform** und **kein Medizinprodukt**.

## Regeln

- Jede Anforderung hat eine feste ID. IDs werden nie neu vergeben.
- Jede Anforderung ist durch mindestens einen automatischen Test prüfbar. Die CI kontrolliert das anhand der Testresultate, siehe [rueckverfolgbarkeit.md](rueckverfolgbarkeit.md) und [ADR 003](adr/003-rueckverfolgbarkeit-als-ci-pruefung.md).
- Die Testebenen sind Unit (`Dicom.Core.Tests`), Integration (`Dicom.Infrastructure.Tests`), API (`Dicom.Api.Tests`), Frontend (Vitest) und E2E (Playwright). Auf jeder genannten Ebene muss es einen bestandenen Test geben.
- **xUnit-Tests** nennen ihre Anforderung mit `[Trait("Requirement", "REQ-xxx")]`, **Vitest- und Playwright-Tests** mit `[REQ-xxx]` im Testnamen.

## Übersicht

| ID | Anforderung | Testebene |
|---|---|---|
| REQ-001 | Eine gültige DICOM-Datei wird eingelesen. | Unit |
| REQ-002 | Patientendaten werden vor dem Speichern pseudonymisiert. | Unit, Integration |
| REQ-003 | Dieselbe Instanz wird nicht doppelt gespeichert. | Integration |
| REQ-004 | Dateien ohne Pflicht-Tags werden mit Grund abgelehnt. | Unit, Integration |
| REQ-005 | Studien sind nach Modalität, Körperregion und Datum filterbar. | API |
| REQ-006 | Nur ausdrücklich erlaubte Tags werden gespeichert. | Unit, Integration |
| REQ-007 | Pseudonyme sind stabil und hängen von einem geheimen Salt ab. | Unit, API |
| REQ-008 | StudyDate und UIDs bleiben unverändert. | Unit, Integration |
| REQ-009 | Unlesbare Dateien brechen den Import nicht ab. | Integration |
| REQ-010 | Jeder Import liefert einen vollständigen Bericht. | Integration |
| REQ-011 | Widersprüchliche Zuordnungen werden abgelehnt. | Integration |
| REQ-012 | Studien, Serien und Instanzen sind über die API abrufbar. | API |
| REQ-013 | Ungültige Eingaben werden verständlich zurückgewiesen. | API |
| REQ-014 | Logs und Fehlermeldungen enthalten keine Patientendaten. | Unit, Integration |
| REQ-015 | Import, Suche und Detail sind über die Web-Oberfläche bedienbar. | Frontend, E2E |

## Prüfkriterien

**REQ-001 – Einlesen.** Aus einer gültigen Datei werden diese Werte korrekt gelesen: Study, Series und SOP Instance UID, Modality, BodyPartExamined, StudyDate, Manufacturer, Rows, Columns und SliceThickness. Fehlt ein optionaler Wert, bleibt er leer, und die Datei gilt weiterhin als gültig. Ist ein optionaler Wert ungültig, zum Beispiel das StudyDate «20251399», bleibt er ebenfalls leer und die Datei gültig. Das Ergebnis enthält dann einen Hinweis mit dem Tag-Namen, nie mit dem Wert.

**REQ-002 – Pseudonymisierung.** Die PatientID wird durch ein Pseudonym ersetzt. Name, Geburtsdatum und alle übrigen identifizierenden Werte werden verworfen. Kein solcher Wert aus den Testdaten kommt im Ergebnis des Einlesens oder in der Datenbank vor.

**REQ-003 – Keine Doppelungen.** Eine Datei mit bereits gespeicherter SOP Instance UID wird übersprungen. Ein zweiter Import derselben Dateien ändert die Anzahl der Datensätze nicht. Das gilt auch, wenn zwei Importe gleichzeitig laufen: Keiner der beiden bricht deswegen ab.

**REQ-004 – Pflicht-Tags.** Pflicht sind PatientID, StudyInstanceUID, SeriesInstanceUID, SOPInstanceUID und Modality. Fehlt eines, ist es leer oder hat es ein ungültiges Format, wird die Datei abgelehnt. Der Grund nennt das betroffene Tag und wird protokolliert.

**REQ-005 – Filter.** Die Filter Modalität, Körperregion, Datum von und Datum bis wirken einzeln und kombiniert. Modalität und Körperregion gehören zur Serie: Sind beide gesetzt, muss dieselbe Serie beide erfüllen. Beide Datumsgrenzen sind eingeschlossen. Studien ohne Datum erscheinen nicht, sobald ein Datumsfilter gesetzt ist.

**REQ-006 – Positivliste.** Gespeichert werden nur die Werte aus der Tabelle «Erlaubte Tags». Jedes andere Tag wird verworfen, auch Freitext, private Tags und verschachtelte Sequenzen. Ein zusätzliches, unbekanntes Tag verändert das Ergebnis nicht.

**REQ-007 – Pseudonyme.** Dieselbe PatientID ergibt mit demselben Salt immer dasselbe Pseudonym, mit einem anderen Salt ein anderes. Verschiedene PatientIDs der Testdaten ergeben verschiedene Pseudonyme. Ohne konfiguriertes Salt startet die Anwendung nicht.

**REQ-008 – Unveränderte Werte.** StudyDate sowie Study, Series und SOP Instance UID stimmen nach dem Speichern exakt mit der Datei überein. Ausnahme: Weicht das StudyDate einer Datei vom bereits gespeicherten Wert ihrer Studie ab, bleibt der erste Wert, auch wenn er leer ist. Der Import-Bericht enthält dann einen Hinweis mit dem Tag-Namen, nie mit dem Wert. Dasselbe gilt für Modality, BodyPartExamined und Manufacturer innerhalb einer Serie. Das ist eine bewusste Abweichung von DICOM PS3.15, siehe [risiken.md](risiken.md).

**REQ-009 – Robustheit.** Eine Datei, die kein lesbares DICOM enthält, wird mit Grund abgelehnt. Alle übrigen Dateien desselben Imports werden normal verarbeitet.

**REQ-010 – Import-Bericht.** Ein Ordner-Import verarbeitet alle Dateien mit der Endung `.dcm`, auch in Unterordnern, in fester, nach Pfad sortierter Reihenfolge. Bei einem Upload gilt die Reihenfolge der Anfrage, unabhängig von der Dateiendung; die Web-Oberfläche sendet die Dateien nach Namen sortiert. Der Bericht nennt die Anzahl eingelesener, übersprungener und abgelehnter Dateien. Die Summe entspricht der Anzahl verarbeiteter Dateien. Jede übersprungene und jede abgelehnte Datei ist mit Grund aufgeführt. Hinweise zu ungültigen optionalen Werten und zu abweichenden Werten erscheinen ebenfalls im Bericht.

**REQ-011 – Eindeutige Zuordnung.** Jede Instanz gehört zu genau einer Serie, jede Serie zu genau einer Studie, jede Studie zu genau einem Pseudonym. Eine Datei wird mit Grund abgelehnt, wenn ihre Studie bereits zu einem anderen Pseudonym, ihre Serie bereits zu einer anderen Studie oder ihre Instanz bereits zu einer anderen Serie gehört. Widersprüche werden vor Doppelungen geprüft: Eine bekannte SOP Instance UID mit anderer Person oder Serie wird abgelehnt, nicht übersprungen.

**REQ-012 – Abruf.** Die API liefert die Studienliste seitenweise mit Gesamtzahl, fest sortiert (neueste zuerst, Studien ohne Datum am Schluss) und mit höchstens 100 Studien pro Seite, eine Studie mit ihren Serien und eine Serie mit ihren Instanzen. Eine unbekannte ID ergibt den Status 404.

**REQ-013 – Eingabeprüfung.** Ein ungültiges Datum, «Datum von» nach «Datum bis» oder eine ungültige Seitenangabe ergibt den Status 400 im Format ProblemDetails. Die Antwort nennt das betroffene Feld, aber nicht den eingegebenen Wert. Ein Import nimmt nur hochgeladene Dateien an, nie einen Ordnerpfad (siehe [ADR 002](adr/002-import-nur-per-upload.md)): 1 bis 100 Dateien, höchstens 20 MB pro Datei und 100 MB pro Anfrage. Ist die ganze Anfrage zu gross, nennt die Antwort statt eines Feldes die Grenze.

**REQ-014 – Keine Patientendaten in Meldungen.** Weder Logs noch Ablehnungsgründe noch Fehlerantworten enthalten identifizierende Tag-Werte aus den Testdaten. Logs enthalten auch keine Dateinamen, weil diese Patientennamen enthalten können. Ein unerwarteter Fehler ergibt eine neutrale Antwort mit Status 500 ohne Ausnahme-Details; das Log nennt nur den Typ der Ausnahme und die Stelle im Code.

**REQ-015 – Oberfläche.** Im Browser lässt sich eine Datei importieren, der Bericht ansehen, die Studie über Filter finden und ihr Detail öffnen. Laden, Fehler, keine Treffer und eine nicht erreichbare API haben je eine verständliche Meldung auf Deutsch. Suchfilter und Seite stehen in der URL und überstehen Neuladen und Zurück-Taste; eine verspätete Antwort ersetzt nie eine neuere. Alle Felder sind beschriftet und mit der Tastatur bedienbar. Jede Seite weist darauf hin, dass die Daten synthetisch sind und die Anwendung kein Medizinprodukt ist.

## Erlaubte Tags

| Tag | Name | Pflicht | Gespeichert |
|---|---|---|---|
| (0010,0020) | PatientID | ja | nur als Pseudonym |
| (0020,000D) | StudyInstanceUID | ja | unverändert |
| (0020,000E) | SeriesInstanceUID | ja | unverändert |
| (0008,0018) | SOPInstanceUID | ja | unverändert |
| (0008,0060) | Modality | ja | unverändert |
| (0018,0015) | BodyPartExamined | nein | unverändert |
| (0008,0020) | StudyDate | nein | unverändert |
| (0008,0070) | Manufacturer | nein | unverändert |
| (0028,0010) | Rows | nein | unverändert |
| (0028,0011) | Columns | nein | unverändert |
| (0018,0050) | SliceThickness | nein | unverändert |

Wie die Pseudonymisierung funktioniert und welche identifizierenden Tags betroffen sind, steht in [pseudonymisierung.md](pseudonymisierung.md).

Das **Geburtsdatum wird ganz verworfen** und nicht auf das Jahr vergröbert, weil keine Anforderung das Jahr braucht.

## Software-Sicherheitsklasse (fiktiv)

Die Software wird fiktiv der **Klasse A** nach IEC 62304 zugeordnet. Sie durchsucht nur technische Metadaten, zeigt keine Bilder an und liefert keine Grundlage für Diagnose oder Behandlung. Ein Fehler könnte deshalb zu einem falschen Suchergebnis führen, aber nach dieser Annahme nicht zu einer Verletzung oder Gesundheitsschädigung.

Bei einem echten Produkt müsste diese Einordnung aus der Zweckbestimmung und einem Risikomanagement nach ISO 14971 hervorgehen.
