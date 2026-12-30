# DICOM-Metadaten

[![CI](https://github.com/alidlaimi/dicom-metadaten/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/alidlaimi/dicom-metadaten/actions/workflows/ci.yml?query=branch%3Amain)

**Eine Full-Stack-Anwendung für Metadaten medizinischer Bilder: ASP.NET Core mit Dependency Injection und async, React mit TypeScript, SQL Server, Tests auf allen Ebenen und eine Rückverfolgbarkeit nach dem Vorbild von IEC 62304, die in der CI geprüft wird – mit synthetischen Daten ohne echte Patientendaten.**

<!-- metrics:start (written by scripts/verify.ps1 -Update, checked by the CI) -->
| Anforderungen mit Nachweis | Unit | Integration | API | Frontend | E2E | Tests der Anwendung | Tests der Nachweis-Prüfung |
|---|---|---|---|---|---|---|---|
| **15 von 15 (100 %)** | 47 | 21 | 41 | 41 | 3 | **153** | 29 |
<!-- metrics:end -->

| Suche | Studien-Detail | Rückverfolgbarkeits-Matrix |
|---|---|---|
| [![Suche mit Filtern und Trefferliste](docs/bilder/suche.png)](docs/bilder/suche.png) | [![Detailseite einer Studie mit Serien und Instanzen](docs/bilder/studie.png)](docs/bilder/studie.png) | [![Matrix mit Anforderungen und Anzahl Tests pro Ebene](docs/bilder/matrix.png)](docs/rueckverfolgbarkeit.md) |

- **Gegenprobe:** In [Pull Request 1](https://github.com/alidlaimi/dicom-metadaten/pull/1) fehlt der einzige Test für REQ-009. Die CI wird [rot](https://github.com/alidlaimi/dicom-metadaten/actions/runs/52743704792) und mit dem Test wieder [grün](https://github.com/alidlaimi/dicom-metadaten/actions/runs/52744306806).
- **Grenzen:** nicht IEC-62304-konform, kein Medizinprodukt, nur synthetische Daten ([Einzelheiten](#ehrliche-grenzen)).
- **Live-Demo:** Ich zeige das Projekt gerne in 15 Minuten.

[Architektur](#architektur) · [Drei Entscheide](#drei-entscheide-die-ich-bewusst-so-getroffen-habe) · [Schnellstart](#schnellstart) · [Dokumentation](#dokumentation)

---

## Was die Anwendung macht

Sie liest DICOM-Dateien ein, pseudonymisiert die Patientendaten noch vor dem Speichern und macht die technischen Metadaten über eine REST-API und eine Web-Oberfläche durchsuchbar. Doppelte Dateien werden übersprungen, unvollständige oder widersprüchliche mit Grund abgelehnt.

## Architektur

```mermaid
flowchart LR
    Browser -->|"127.0.0.1:8080"| Web
    subgraph Docker Compose
        Web["web<br/>nginx, React, TypeScript"] -->|"/api"| Api
        subgraph Api["api (von aussen nicht erreichbar)"]
            direction TB
            Http["Dicom.Api<br/>ASP.NET Core"] --> Infra["Dicom.Infrastructure<br/>Import, EF Core"]
            Http --> Core["Dicom.Core<br/>Einlesen, Pseudonymisierung"]
            Infra --> Core
        end
        Api --> Db[("db<br/>SQL Server")]
    end
```

## Drei Entscheide, die ich bewusst so getroffen habe

1. **Core ohne Datenbank.** `Dicom.Core` kennt weder EF Core noch ASP.NET Core. Die heikelste Logik ist darum ohne Datenbank in Millisekunden testbar. ([ADR 001](docs/adr/001-core-ohne-datenbank.md))
2. **Pseudonymisierung beim Einlesen.** Name und Geburtsdatum werden verworfen, die Patienten-ID wird mit HMAC-SHA256 ersetzt. Gespeichert wird nur, was auf einer Positivliste steht. Ein Test durchsucht alle Textspalten der Datenbank nach Klartext-Werten. ([Pseudonymisierung](docs/pseudonymisierung.md))
3. **Rückverfolgbarkeit als CI-Prüfung.** Die Matrix entsteht aus echten Testresultaten. Fehlt für eine Anforderung der Nachweis, wird die CI rot. Auch die Kennzahlen oben prüft die CI. ([ADR 003](docs/adr/003-rueckverfolgbarkeit-als-ci-pruefung.md))

## Schnellstart

Voraussetzungen: Windows, Git und ein laufendes Docker Desktop. Der erste Start lädt mehrere Container-Images und dauert entsprechend länger.

```powershell
git clone https://github.com/alidlaimi/dicom-metadaten.git
cd dicom-metadaten
powershell -ExecutionPolicy Bypass -File scripts/setup.ps1
docker compose up -d --build --wait
```

`setup.ps1` erzeugt ein zufälliges Datenbank-Passwort und das Salt für die Pseudonyme in `.env`, ohne sie anzuzeigen.

1. Öffne http://localhost:8080/import.
2. Importiere **zuerst gültige Dateien** aus `testdata/01-valid`, zum Beispiel die drei aus `study-01/series-1`. Erwartet: 3 eingelesen.
3. Importiere **danach alle neun Dateien** aus `testdata/02-faulty`. Erwartet: 0 eingelesen, 1 übersprungen, 8 abgelehnt, jede mit Grund.
4. Suche die Studie und öffne ihre Detailseite.

**Warum diese Reihenfolge?** Bei Widersprüchen gilt der zuerst gespeicherte Wert. `conflicting-patient.dcm` ordnet Studie 1 einer falschen Person zu. Käme diese Datei zuerst, würden danach die richtigen Dateien abgelehnt.

Beenden: `docker compose down`. Mit `docker compose down --volumes` werden auch die Daten gelöscht.

Für die Entwicklung mit Swagger und schnellem Neuladen gibt es `scripts/start.ps1` (braucht zusätzlich das .NET-10-SDK und Node.js 22), für alle Tests `scripts/verify.ps1`.

## Ehrliche Grenzen

- **Nach dem Vorbild von IEC 62304, nicht konform.** Es gibt keinen vollständigen Software-Lebenszyklus-Prozess, kein Risikomanagement nach ISO 14971 und keine unabhängige Prüfung. Die Einordnung in Klasse A ist fiktiv.
- **Kein Medizinprodukt**, nicht für Diagnose oder Behandlung.
- **Nur synthetische Daten.** Alle Personen sind erfunden und die Dateien per Skript erzeugt. Mit Dateien echter Geräte wurde nicht getestet.
- **Pseudonymisiert, nicht anonymisiert.** Untersuchungsdatum und UIDs bleiben unverändert und erlauben eine Verknüpfung mit dem Ursprungssystem. Das ist eine [bewusste Abweichung von DICOM PS3.15](docs/risiken.md#bewusste-abweichung-von-dicom-ps315).
- **Keine Bildanzeige**, nur Metadaten.
- **Keine Anmeldung und keine Benutzerverwaltung.** Die Anwendung ist nur für den lokalen Betrieb gedacht. Ein Zugriffsschutz wäre der nächste Schritt.

## Dokumentation

| Dokument | Inhalt |
|---|---|
| [Anforderungen](docs/anforderungen.md) | Anforderungen mit Prüfkriterien, erlaubte Tags, fiktive Sicherheitsklasse |
| [Rückverfolgbarkeit](docs/rueckverfolgbarkeit.md) | Matrix: Anforderung → Tests → Ergebnis |
| [Risiken](docs/risiken.md) | Risiken, Gegenmassnahmen und Restrisiken |
| [SOUP-Liste](docs/soup.md) | verwendete Pakete mit Version, Lizenz und Zweck |
| [Pseudonymisierung](docs/pseudonymisierung.md) | betroffene Tags, HMAC und warum kein einfacher Hash |
| [ADR 001](docs/adr/001-core-ohne-datenbank.md), [002](docs/adr/002-import-nur-per-upload.md), [003](docs/adr/003-rueckverfolgbarkeit-als-ci-pruefung.md) | Architektur-Entscheide |
| [CI](.github/workflows/ci.yml) | Tests, Rückverfolgbarkeit, Container, Suche nach Geheimnissen |

## Wie das Projekt entstanden ist

Das Projekt ist mit [Claude Code](https://claude.com/claude-code) entstanden: Der KI-Assistent hat Code, Tests und Dokumentation nach meinen Vorgaben geschrieben. Anforderungen, Entscheide und Abnahme jedes Schritts lagen bei mir.

## Lizenz

[MIT](LICENSE) © 2026 Ali Dlaimi
