import type { ApiError, ImportFileResult } from './api/client'

export const outcomeLabels: Record<ImportFileResult['outcome'], string> = {
  imported: 'Eingelesen',
  skipped: 'Übersprungen',
  rejected: 'Abgelehnt',
}

const fieldLabels: Record<string, string> = {
  modality: 'Modalität',
  bodyPart: 'Körperregion',
  dateFrom: 'Datum von',
  dateTo: 'Datum bis',
  page: 'Seite',
  id: 'Nummer',
  files: 'Dateien',
}

/** English messages of the API and their translation. "$1" stands for a tag name or a number. */
const messages: [RegExp, string][] = [
  [/^Not a readable DICOM file$/, 'Keine lesbare DICOM-Datei'],
  [/^File could not be opened$/, 'Datei konnte nicht geöffnet werden'],
  [/^Required tag missing: (\w+)$/, 'Pflicht-Tag fehlt: $1'],
  [/^Required tag invalid: (\w+)$/, 'Pflicht-Tag ist ungültig: $1'],
  [/^SOP Instance UID already exists$/, 'Instanz ist bereits gespeichert (gleiche SOP Instance UID)'],
  [/^Study belongs to a different patient$/, 'Studie gehört bereits zu einer anderen Person'],
  [/^Series belongs to a different study$/, 'Serie gehört bereits zu einer anderen Studie'],
  [/^Instance belongs to a different series$/, 'Instanz gehört bereits zu einer anderen Serie'],
  [/^Optional tag invalid: (\w+)$/, 'Ungültiger Wert wurde weggelassen: $1'],
  [/^Value differs from the stored study: (\w+)$/, 'Weicht von der gespeicherten Studie ab, der erste Wert bleibt: $1'],
  [/^Value differs from the stored series: (\w+)$/, 'Weicht von der gespeicherten Serie ab, der erste Wert bleibt: $1'],
  [/^Between 1 and (\d+) files are allowed\.$/, 'Erlaubt sind 1 bis $1 Dateien.'],
  [/^File (\d+) is larger than (\d+) MB\.$/, 'Datei Nummer $1 ist grösser als $2 MB.'],
  [/^.*Request body too large.*$/, 'Alle Dateien zusammen sind zu gross. Erlaubt sind höchstens 100 MB.'],
  [/^dateFrom must not be after dateTo\.$/, '«Datum von» darf nicht nach «Datum bis» liegen.'],
]

/** Returns undefined for an unknown message. */
export function translate(message: string): string | undefined {
  const entry = messages.find(([pattern]) => pattern.test(message))
  return entry && message.replace(entry[0], entry[1])
}

/** An unknown message is shown in English, so that no information gets lost. */
export const translateOrKeep = (message: string) => translate(message) ?? message

export function describeError(error: ApiError): string[] {
  switch (error.kind) {
    case 'unreachable':
      return ['Die API ist nicht erreichbar. Bitte prüfen, ob sie gestartet ist.']
    case 'notFound':
      return ['Dieser Eintrag wurde nicht gefunden.']
    case 'server':
      return ['In der API ist ein unerwarteter Fehler aufgetreten.']
    case 'invalid':
      return Object.entries(error.fields).flatMap(([field, texts]) =>
        texts.map((text) => translate(text) ?? `Ungültige Eingabe im Feld «${fieldLabels[field] ?? field}».`),
      )
  }
}
