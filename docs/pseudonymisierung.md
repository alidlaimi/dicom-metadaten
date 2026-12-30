# Pseudonymisierung

Die Pseudonymisierung geschieht beim Einlesen in `Dicom.Core`, vor jedem Speichern. Sie orientiert sich am De-Identification-Profil in DICOM PS3.15, setzt es aber nicht vollständig um. Die bewussten Abweichungen stehen in [risiken.md](risiken.md).

## Betroffene Tags

| Tag | Name | Behandlung |
|---|---|---|
| (0010,0020) | PatientID | durch das Pseudonym ersetzt |
| (0010,0010) | PatientName | verworfen |
| (0010,0030) | PatientBirthDate | verworfen |
| (0010,0040) | PatientSex | verworfen |
| (0010,1040) | PatientAddress | verworfen |
| (0010,1002) | OtherPatientIDsSequence | verworfen |
| (0008,0080) | InstitutionName | verworfen |
| (0008,0090) | ReferringPhysicianName | verworfen |
| (0008,0050) | AccessionNumber | verworfen |
| (0008,1030) | StudyDescription (Freitext) | verworfen |
| – | private Tags | verworfen |
| – | **alle übrigen Tags ausserhalb der Positivliste** | verworfen |

Die namentlich genannten Tags kommen in den Testdaten vor. Entscheidend ist die letzte Zeile: Was nicht auf der [Positivliste](anforderungen.md#erlaubte-tags) steht, hat im Ergebnis gar kein Feld.

## So entsteht das Pseudonym

`Pseudonym = HMAC-SHA256(Schlüssel = Salt, Nachricht = PatientID)`, dargestellt als 64 Hex-Zeichen.

- **Stabil:** Dieselbe PatientID ergibt mit demselben Salt immer dasselbe Pseudonym. So bleiben die Studien einer Person verbunden.
- **Geheim:** Das Salt wird zufällig erzeugt und liegt nur in `.env`. Es ist mindestens 32 Zeichen lang.
- **Nicht wechselbar:** Mit einem neuen Salt passen neue Pseudonyme nicht mehr zu den gespeicherten.

## Warum kein einfacher Hash?

PatientIDs sind oft kurz und nach einem Muster aufgebaut, zum Beispiel sechsstellige Zahlen. Bei einem einfachen SHA-256 kann jeder alle möglichen IDs durchrechnen und mit den gespeicherten Werten vergleichen. Bei einer Million Möglichkeiten dauert das auf einem normalen Rechner höchstens Sekunden.

HMAC bezieht einen geheimen Schlüssel ein. Wer nur die Datenbank kennt, kann keine Vergleichswerte berechnen, weil der Schlüssel fehlt.

Auch `SHA256(Salt + PatientID)` ist schwächer: Diese Bauweise ist bei SHA-256 anfällig für Längenerweiterungs-Angriffe. HMAC ist als Standard (RFC 2104) genau für Hashes mit Schlüssel entworfen und vermeidet das.

**Grenze:** Wer das Salt kennt, kann die IDs wieder durchprobieren. Der Schutz ist nur so gut wie die Geheimhaltung des Salts.
