import { expect, test } from 'vitest'
import manifest from '../../testdata/manifest.json'
import { translate, translateOrKeep } from './translations'

const reasons = [...new Set(manifest.flatMap((entry) => entry.reason ?? []))]

test.each(reasons)('[REQ-015] reason from the test data has a translation: %s', (reason) => {
  expect(translate(reason)).toBeTruthy()
})

test.each([
  ['Required tag missing: PatientID', 'Pflicht-Tag fehlt: PatientID'],
  ['Required tag invalid: Modality', 'Pflicht-Tag ist ungültig: Modality'],
  ['Optional tag invalid: StudyDate', 'Ungültiger Wert wurde weggelassen: StudyDate'],
  ['Value differs from the stored study: StudyDate', 'Weicht von der gespeicherten Studie ab, der erste Wert bleibt: StudyDate'],
  ['Value differs from the stored series: Modality', 'Weicht von der gespeicherten Serie ab, der erste Wert bleibt: Modality'],
  ['Instance belongs to a different series', 'Instanz gehört bereits zu einer anderen Serie'],
  ['File could not be opened', 'Datei konnte nicht geöffnet werden'],
  ['File 2 is larger than 20 MB.', 'Datei Nummer 2 ist grösser als 20 MB.'],
  [
    'Failed to read the request form. Request body too large. The max request body size is 104857600 bytes.',
    'Alle Dateien zusammen sind zu gross. Erlaubt sind höchstens 100 MB.',
  ],
])('[REQ-015] translates: %s', (english, german) => {
  expect(translate(english)).toBe(german)
})

test('[REQ-015] an unknown message stays visible', () => {
  expect(translateOrKeep('Something new')).toBe('Something new')
})
