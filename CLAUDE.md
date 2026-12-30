# DICOM-Metadaten

Full-Stack-Anwendung, die Metadaten aus DICOM-Dateien einliest, pseudonymisiert, in SQL Server speichert und über REST-API und Web-Oberfläche durchsuchbar macht. Nach dem Vorbild von IEC 62304, **nicht** konform und kein Medizinprodukt.

## Stack

- Backend: .NET 10 (LTS), ASP.NET Core, EF Core 10, fo-dicom. Microsoft-Pakete bleiben auf 10.0.x, weil 11.x kein .NET 10 unterstützt.
- Datenbank: SQL Server 2022 in Docker, nur an 127.0.0.1 gebunden
- Frontend: React mit TypeScript, Vite
- Tests: xUnit, WebApplicationFactory, Testcontainers, Vitest, Playwright

## Struktur

- `src/Dicom.Core`: Domäne und DICOM-Logik, ohne Datenbank (siehe `docs/adr/001-core-ohne-datenbank.md`)
- `src/Dicom.Infrastructure`: EF Core
- `src/Dicom.Api`: Web-API
- `tests/Dicom.Core.Tests`, `tests/Dicom.Infrastructure.Tests`, `tests/Dicom.Api.Tests`
- `web/`: Frontend (`src/pages` Seiten, `src/api` Zugriff auf die API, `src/translations.ts` deutsche Texte, `e2e` Playwright)
- `tools/Traceability`: prüft die Testresultate gegen `docs/anforderungen.md` und schreibt `docs/rueckverfolgbarkeit.md` (nie von Hand ändern), siehe ADR 003
- `.github/workflows/ci.yml`: Tests, Container und gitleaks. Actions nur mit festem Commit-SHA, nur Leserechte, keine GitHub-Secrets
- `tools/GenerateApiTypes`: erzeugt die TypeScript-Typen, getrennt von `web/` wegen TypeScript 5
- `tools/GenerateTestData`: erzeugt die synthetischen Dateien in `testdata/`; `testdata/manifest.json` nennt das erwartete Import-Ergebnis
- `docs/anforderungen.md`, `docs/soup.md`, `docs/risiken.md`, `docs/pseudonymisierung.md`: bei Änderungen mitpflegen

## Befehle

- Einrichten, auch nach neuen Schlüsseln in `.env.example`: `powershell -ExecutionPolicy Bypass -File scripts/setup.ps1` (ergänzt nur fehlende Schlüssel, gibt nichts aus)
- **Alles lokal starten:** `powershell -ExecutionPolicy Bypass -File scripts/start.ps1` (Datenbank, Migrationen, API und Oberfläche; http://localhost:5173, Swagger unter http://localhost:5184/swagger)
- Nur die Datenbank: `docker compose up -d --wait db`, stoppen mit `docker compose down`
- **Alles in Containern:** `docker compose up -d --build --wait`, dann http://localhost:8080 (nutzt dieselbe Datenbank wie `start.ps1`)
- **Vor jedem Commit:** `powershell -ExecutionPolicy Bypass -File scripts/verify.ps1` (alle Tests und Rückverfolgbarkeit; mit `-Update` werden `docs/rueckverfolgbarkeit.md` und die Kennzahlen im `README.md` erneuert)
- Container testen: `node scripts/test-containers.mjs` (eigenes Compose-Projekt, zufällige Passwörter)
- Backend: `dotnet build`, `dotnet test` (die Infrastructure- und die API-Tests brauchen ein laufendes Docker)
- Migration anlegen: `dotnet tool restore`, dann `dotnet ef migrations add <Name> --project src/Dicom.Infrastructure` (lokales Tool, keine Verbindung nötig)
- Testdaten neu erzeugen: `dotnet run --project tools/GenerateTestData`
- Frontend, im Ordner `web`: `npm ci`, `npm run build`, `npm run lint`, `npm test` (Vitest), `npm run test:e2e` (Playwright; braucht Docker und einmalig `npx playwright install chromium`)
- Nach einer Änderung an der API: `powershell -ExecutionPolicy Bypass -File scripts/update-api-types.ps1` (erneuert `web/openapi.json` und `web/src/api/schema.d.ts`, beide nie von Hand ändern)
- Screenshots für das README erneuern, im Ordner `web`: `npm run screenshots` (eigene Datenbank wie bei den E2E-Tests)

## Arbeitsregeln

- Ein Meilenstein nach dem anderen. Danach anhalten, Ergebnis zeigen und auf das OK warten.
- Bei jedem Meilenstein die neuen C#-Konzepte in 3–5 einfachen Sätzen erklären, dazu 4–5 Sätze fürs Gespräch.
- Einfach und lauffähig vor gross und halbfertig.
- Vor jedem Commit-Vorschlag laufen alle Tests grün.
- Git-Commits macht der Benutzer selbst. Claude schlägt nur die Commit-Nachricht vor.
- Dokumentation auf Deutsch mit Schweizer Rechtschreibung (immer «ss»). Code, Bezeichner und Kommentare auf Englisch.
- Ehrlich dokumentieren: keine Konformität behaupten, Zahlen nur aus echten Läufen.

## Tests

- xUnit nennt die Anforderung mit `[Trait("Requirement", "REQ-xxx")]`, Vitest und Playwright mit `[REQ-xxx]` im Testnamen.
- Eine neue englische Meldung der API braucht eine Übersetzung in `web/src/translations.ts`.
- Playwright startet einen eigenen, leeren SQL Server mit zufälligem Passwort und Salt. Es nutzt weder `.env` noch die Entwicklungsdatenbank.

## Sicherheit und Datenschutz, ohne Ausnahme

- Keine echten Patientendaten. DICOM-Testdateien werden synthetisch mit fo-dicom erzeugt, mit erkennbar erfundenen Personen wie «Muster^Max».
- Identifizierende Tags werden beim Einlesen pseudonymisiert, nach dem Vorbild von DICOM PS3.15. Sie gelangen nie im Klartext in die Datenbank.
- `.env` nie lesen, nie ausgeben, nie committen. Darum auch kein `docker compose config` und kein `docker inspect` auf dem Datenbank-Container: Beide zeigen das Passwort.
- Passwörter, Schlüssel und Connection-Strings mit Passwort nie in Code, Tests, Logs oder Ausgaben.

## Nicht im Umfang

Bildanzeige und Bildverarbeitung, PACS, DICOMweb, Anbindung an echte Systeme, Anmeldung, Benutzerverwaltung, Cloud.
