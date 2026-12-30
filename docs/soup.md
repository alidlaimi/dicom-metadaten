# SOUP-Liste

SOUP (Software of Unknown Provenance) ist zugekaufte oder frei verfügbare Software, die nicht nach einem dokumentierten Medizinsoftware-Prozess für dieses Projekt entwickelt wurde. Die Liste folgt dem Vorbild von IEC 62304. Stand: 2026-12-30.

## Teil der Anwendung

| Paket | Version | Lizenz | Zweck | Folge bei einem Fehler |
|---|---|---|---|---|
| fo-dicom | 5.2.6 | MS-PL | DICOM-Dateien lesen; Testdaten erzeugen | Werte falsch gelesen |
| .NET und ASP.NET Core Runtime | 10.0.16 | MIT | Laufzeit, Web-API, Dependency Injection | Ausfall der Anwendung |
| Microsoft.EntityFrameworkCore.SqlServer | 10.0.16 | MIT | Datenbankzugriff und Migrationen | Daten falsch gespeichert oder gelesen |
| Microsoft.AspNetCore.OpenApi | 10.0.16 | MIT | API-Beschreibung | Dokumentation falsch |
| Swashbuckle.AspNetCore.SwaggerUI | 11.0.1 | MIT | Swagger-Oberfläche, nur in der Entwicklungsumgebung | Dokumentation nicht bedienbar |
| Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore | 10.0.16 | MIT | Datenbank-Prüfung für `/health` | Ausfall wird nicht gemeldet |
| SQL Server 2022 (Developer Edition) | CU27 | proprietär | relationale Datenbank | Datenverlust oder Ausfall |
| nginx (Image nginx-unprivileged) | 1.30.6 | BSD-2-Clause (nginx), Apache-2.0 (Image) | Web-Oberfläche ausliefern, `/api` weiterleiten | Oberfläche nicht erreichbar |
| react, react-dom | 19.3.1 | MIT | Web-Oberfläche | Anzeige falsch |
| react-router | 7.18.8 | MIT | Seiten und URL der Web-Oberfläche | Falsche Seite oder falscher Filter |

Die Developer Edition von SQL Server ist nur für Entwicklung und Test lizenziert, nicht für den produktiven Betrieb.

## Nur für Entwicklung und Test

Diese Werkzeuge sind nicht Teil der laufenden Anwendung.

| Paket | Version | Lizenz | Zweck |
|---|---|---|---|
| xunit | 2.9.3 | Apache-2.0 | Testframework |
| xunit.runner.visualstudio | 3.1.4 | Apache-2.0 | Tests mit `dotnet test` ausführen |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | Test-Infrastruktur |
| coverlet.collector | 6.0.4 | MIT | Testabdeckung messen |
| Testcontainers.MsSql | 4.17.0 | MIT | SQL Server für Integrationstests |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT | API-Tests im Speicher |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 | MIT | Migrationen anlegen |
| dotnet-ef (lokales Tool) | 10.0.16 | MIT | Migrationen anlegen |
| XunitXml.TestLogger | 8.1.0 | MIT | Testresultate mit Traits schreiben |
| gitleaks | 8.30.1 | MIT | Geheimnisse in der Git-Historie suchen |
| Node.js (Image) | 22.24.0 | MIT | Frontend im Container bauen |
| .NET SDK (Image) | 10.0.405 | MIT | API im Container bauen |
| typescript | 7.1.2 | Apache-2.0 | Typprüfung |
| vite | 8.4.6 | MIT | Frontend bauen |
| vitest | 5.1.2 | MIT | Frontend-Tests |
| jsdom | 29.1.1 | MIT | Browser-Nachbildung für Vitest |
| @testing-library/react, dom, user-event | 16.3.3, 10.4.2, 14.6.15 | MIT | Komponenten wie eine Person bedienen |
| @playwright/test | 1.66.1 | Apache-2.0 | E2E-Tests im Browser |
| openapi-typescript | 7.13.0 | MIT | TypeScript-Typen aus der API-Beschreibung erzeugen |
| typescript (nur in `tools/GenerateApiTypes`) | 5.9.3 | Apache-2.0 | wird von openapi-typescript verlangt |
| oxlint | 1.100.0 | MIT | Frontend-Code prüfen |

## Bekannte Schwachstellen

Geprüft am 2026-12-30 mit `dotnet list package --vulnerable --include-transitive` und `npm audit`: keine gemeldet. Diese Prüfung findet nur Schwachstellen, die in den Datenbanken von NuGet und npm erfasst sind. SQL Server, nginx, die .NET-Laufzeit und die Container-Images deckt sie nicht ab. Bekannte funktionale Fehler (Anomalien) der Pakete wurden nicht systematisch ausgewertet.

## Pflege

Die Liste führt nur direkt eingebundene Pakete. Die Versionen der indirekten npm-Pakete stehen in `web/package-lock.json` und `tools/GenerateApiTypes/package-lock.json`. `react-router` 8 und neuere Versionen von `jsdom` brauchen ein neueres Node.js als 22.15 und wurden darum nicht gewählt. Bei jedem neuen oder aktualisierten Paket wird die Liste angepasst.
