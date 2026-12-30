# Risikoliste

Kurze, fiktive Risikoliste nach dem Vorbild von IEC 62304 und ISO 14971. Sie ersetzt kein Risikomanagement. Die Einstufungen sind Schätzungen, keine gemessenen Werte.

| ID | Risiko | Mögliche Folge | Einstufung ohne Massnahme | Gegenmassnahme | Anforderung | Restrisiko |
|---|---|---|---|---|---|---|
| RISK-01 | Patientendaten gelangen im Klartext in die Datenbank. | Verletzung der Privatsphäre | hoch | Pseudonymisierung beim Einlesen, vor jedem Speichern | REQ-002 | gering |
| RISK-02 | Patientendaten stecken in unerwarteten Tags, zum Beispiel in Freitext, privaten Tags oder Sequenzen. | Verletzung der Privatsphäre | hoch | Positivliste statt Verbotsliste | REQ-006 | gering, siehe unten |
| RISK-03 | Patientendaten erscheinen in Logs oder Fehlermeldungen. | Verletzung der Privatsphäre | mittel | Meldungen nennen Tag-Namen, nie Tag-Werte; Logs ohne Dateinamen | REQ-014 | gering |
| RISK-04 | Pseudonyme lassen sich durch Ausprobieren von PatientIDs zurückrechnen. | Person wird wieder erkennbar | hoch | Schlüsselgebundener Hash mit geheimem Salt; ohne Salt kein Start | REQ-007 | gering, solange das Salt geheim bleibt |
| RISK-05 | Studien oder Serien werden der falschen Person zugeordnet. | Verwechslung | hoch | Widersprüchliche Dateien ablehnen | REQ-011 | gering, siehe unten |
| RISK-06 | Dieselbe Instanz wird mehrfach gespeichert. | Falsche Anzahl und Treffer | mittel | Prüfung vor dem Speichern und eindeutiger Index auf der SOP Instance UID, auch bei gleichzeitigen Importen | REQ-003 | gering |
| RISK-07 | Unvollständige oder defekte Dateien werden unbemerkt übernommen oder ausgelassen. | Lücken im Datenbestand | mittel | Ablehnung mit Grund und vollständiger Bericht | REQ-004, REQ-009, REQ-010 | gering |
| RISK-08 | Die Suche zeigt falsche oder fehlende Studien. | Falsche Schlüsse aus der Trefferliste | mittel | Getestete Filter, Ablehnung ungültiger Eingaben | REQ-005, REQ-013 | gering; Studien ohne Datum fehlen bei Datumsfiltern bewusst |
| RISK-09 | Unveränderte Datumswerte und UIDs erlauben eine Verknüpfung mit anderen Systemen. | Person wird wieder erkennbar | mittel | Bewusst akzeptiert; nur synthetische Daten | REQ-008 | **mittel**, siehe unten |
| RISK-10 | Über den Import werden fremde Dateien des Servers gelesen, oder ein Dateiname dient als Pfad. | Datenabfluss | hoch | Nur Uploads, Dateiname nur als Beschriftung | REQ-013, REQ-014 | gering |
| RISK-11 | Sehr viele oder sehr grosse Uploads überlasten die Anwendung. | Ausfall | mittel | Grenzen für Anzahl und Grösse | REQ-013 | gering bei lokalem Betrieb |

## Bewusste Abweichung von DICOM PS3.15

Das Basic Application Level Confidentiality Profile in DICOM PS3.15 (Anhang E) sieht vor, das StudyDate zu leeren oder zu ersetzen und die UIDs durch neue zu ersetzen. **Dieses Projekt lässt beides unverändert.**

**Begründung**
- Das StudyDate wird für den Datumsfilter gebraucht (REQ-005).
- Die UIDs werden für die Doppelungs-Prüfung und die eindeutige Zuordnung gebraucht (REQ-003, REQ-011).

PS3.15 kennt für solche Fälle eigene Optionen, um Datumswerte und UIDs zu behalten. Das Projekt orientiert sich daran, beansprucht aber nicht, das Profil oder diese Optionen vollständig umzusetzen.

**Restrisiko (RISK-09)**
- Wer Zugriff auf das Ursprungssystem hat, kann eine Studie über ihre UID direkt der Person zuordnen.
- Ein Untersuchungsdatum kann zusammen mit Modalität und Körperregion auf eine Person hinweisen, wenn weitere Informationen bekannt sind.
- Die Daten sind darum **pseudonymisiert, nicht anonymisiert**.

Das Restrisiko ist hier nur tragbar, weil alle Daten synthetisch sind. Für echte Daten wären zum Beispiel verschobene Datumswerte, neu erzeugte UIDs mit getrennt verwahrter Zuordnung und ein Zugriffsschutz zu prüfen.

## Weitere Restrisiken

- **Falsch befüllte erlaubte Tags (RISK-02):** Steht ein Patientenname im Feld Manufacturer oder BodyPartExamined, wird er übernommen. Die Positivliste prüft das Tag, nicht die Bedeutung seines Inhalts.
- **Gleiche PatientID in mehreren Spitälern (RISK-05):** Zwei Personen mit derselben PatientID erhalten dasselbe Pseudonym. Für mehrere Quellen müsste die Quelle in das Pseudonym einfliessen.
- **Dateinamen im Import-Bericht (RISK-03):** Der Bericht nennt Dateinamen, damit abgelehnte Dateien auffindbar sind. Enthält ein Dateiname einen Patientennamen, sieht ihn die Person, die importiert.
- **Keine Anmeldung:** Zugriffsschutz ist nicht Teil des Projekts. Die Anwendung ist nur für den lokalen Betrieb gedacht.
- **Abgeschnittene Dateien (RISK-07):** Bricht eine Datei erst nach den Pflicht-Tags ab, kann sie als gültig gelten. Dahinter liegende optionale Werte fehlen dann ohne Hinweis. DICOM-Dateien enthalten keine Prüfsumme, an der sich das sicher erkennen liesse.
- **Der erste Wert gilt (RISK-05):** Bei Widersprüchen bleibt, was zuerst gespeichert wurde. War die erste Datei die falsche, werden danach die richtigen abgelehnt. Der Bericht macht das sichtbar, die Korrektur ist Handarbeit.
- **Andere Dateiendungen (RISK-07):** Der Ordner-Import beachtet nur `.dcm`. DICOM-Dateien ohne diese Endung werden nicht verarbeitet und nicht gemeldet.
- **Datenbank-Konto (RISK-10):** Die Anwendung verbindet sich lokal als `sa`, also mit vollen Rechten. Für einen echten Betrieb bräuchte es ein eigenes Konto mit minimalen Rechten.
- **Protokolle von Bibliotheken (RISK-03):** Eigene Meldungen enthalten keine Dateninhalte. EF Core protokolliert Datenbankfehler aber selbst, und solche Meldungen können gespeicherte Werte wie eine UID nennen. Identifizierende Werte sind zu diesem Zeitpunkt bereits verworfen.
