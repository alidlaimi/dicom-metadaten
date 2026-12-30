# ADR 002: Import über die API nur per Upload

- **Status:** angenommen
- **Datum:** 2026-12-30

## Kontext

Der Import-Dienst kann einen ganzen Ordner einlesen. Naheliegend wäre, dass `POST /api/imports` einen Ordnerpfad entgegennimmt. Dann könnte aber jede Person mit Zugriff auf die API beliebige Ordner des Servers ansprechen und über den Bericht erfahren, welche Dateien es dort gibt.

## Entscheid

- `POST /api/imports` nimmt **nur hochgeladene Dateien** an, nie einen Pfad.
- Erlaubt sind 1 bis 100 Dateien, höchstens 20 MB pro Datei und 100 MB pro Anfrage.
- Der Dateiname eines Uploads ist nur eine Beschriftung im Bericht. Er wird nie als Pfad verwendet und nie protokolliert.
- Der Ordner-Import bleibt als interner Dienst. Beide Wege nutzen dieselbe Methode `ImportService.ImportAsync`.

## Folgen

- Die API kann keine Dateien des Servers lesen.
- Uploads bleiben im Arbeitsspeicher und werden nicht als temporäre Datei abgelegt. Eine Anfrage kann dafür bis zu 100 MB Speicher belegen.
- Grosse Bestände müssen in mehreren Anfragen hochgeladen werden. Das ist unproblematisch, weil ein wiederholter Import keine Doppelungen erzeugt.
- Bei einem Upload gilt die Reihenfolge der Anfrage. Der Ordner-Import sortiert nach Pfad.

## Verworfene Alternative

Ein Pfad mit einer Liste erlaubter Ordner wäre möglich. Die Prüfung ist aber fehleranfällig, zum Beispiel bei `..` oder symbolischen Links, und bringt für dieses Projekt keinen Nutzen.
