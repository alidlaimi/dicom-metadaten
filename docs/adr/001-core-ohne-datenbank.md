# ADR 001: Schichten – Core ohne Datenbank

- **Status:** angenommen
- **Datum:** 2026-12-30

## Kontext

Die Anwendung liest DICOM-Metadaten, pseudonymisiert sie, speichert sie in SQL Server und stellt sie über eine REST-API bereit. Das Einlesen und die Pseudonymisierung sind die fachlich heikelsten Teile. Sie müssen schnell und gründlich testbar sein.

## Entscheid

Die Lösung besteht aus drei Schichten:

| Projekt | Aufgabe | Darf verweisen auf |
|---|---|---|
| `Dicom.Core` | Domäne, Einlesen, Pseudonymisierung | nur fo-dicom |
| `Dicom.Infrastructure` | EF Core, SQL Server | `Dicom.Core` |
| `Dicom.Api` | HTTP, Dependency Injection, Konfiguration | `Dicom.Core`, `Dicom.Infrastructure` |

`Dicom.Core` kennt weder EF Core noch SQL Server noch ASP.NET Core, damit die DICOM-Logik ohne Datenbank testbar ist.

## Folgen

- Die Core-Tests brauchen weder Docker noch eine Datenbank.
- Die Datenbank liesse sich austauschen, ohne die DICOM-Logik zu ändern.
- Es braucht etwas mehr Struktur: drei Projekte statt eines, und Core-Typen müssen auf Datenbank-Entitäten abgebildet werden.

## Verworfene Alternative

Ein einziges Projekt wäre für diese Grösse einfacher. Datenbankzugriffe könnten dann aber unbemerkt in die DICOM-Logik geraten, und deren Tests bräuchten eine Datenbank.
