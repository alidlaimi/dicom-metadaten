import { fireEvent, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import type { ImportReport } from '../api/client'
import { json, mockApi, renderAt } from '../test/helpers'

const file = (name: string, size = 1) => {
  const result = new File(['x'], name)
  Object.defineProperty(result, 'size', { value: size })
  return result
}

test('[REQ-010] [REQ-015] shows the report in German, files are sent sorted by name', async () => {
  const report: ImportReport = {
    imported: 1,
    skipped: 0,
    rejected: 1,
    files: [
      { fileName: 'a.dcm', outcome: 'imported', reason: null, warnings: ['Optional tag invalid: StudyDate'] },
      { fileName: 'b.dcm', outcome: 'rejected', reason: 'Required tag missing: PatientID', warnings: [] },
    ],
  }
  const api = mockApi(() => json(report))
  renderAt('/import')

  await userEvent.upload(screen.getByLabelText('DICOM-Dateien'), [file('b.dcm'), file('a.dcm')])
  await userEvent.click(screen.getByRole('button', { name: 'Importieren' }))

  expect(await screen.findByText('1 eingelesen, 0 übersprungen, 1 abgelehnt')).toBeTruthy()
  const rows = screen.getAllByRole('row')
  expect(within(rows[1]).getByText('Ungültiger Wert wurde weggelassen: StudyDate')).toBeTruthy()
  expect(within(rows[2]).getByText('Abgelehnt')).toBeTruthy()
  expect(within(rows[2]).getByText('Pflicht-Tag fehlt: PatientID')).toBeTruthy()

  const body = api.mock.lastCall?.[1]?.body as FormData
  expect(body.getAll('files').map((entry) => (entry as File).name)).toEqual(['a.dcm', 'b.dcm'])
})

test.each([
  ['no file', [], 'Bitte mindestens eine Datei auswählen.'],
  ['too many files', Array.from({ length: 101 }, (_, i) => file(`${i}.dcm`)), 'Erlaubt sind höchstens 100 Dateien.'],
  ['too large file', [file('gross.dcm', 20 * 1024 * 1024 + 1)], 'Die Datei «gross.dcm» ist grösser als 20 MB.'],
  ['too large in total', Array.from({ length: 6 }, (_, i) => file(`${i}.dcm`, 19 * 1024 * 1024)), 'Alle Dateien zusammen sind grösser als 100 MB.'],
])('[REQ-013] [REQ-015] %s: message without a request', async (_, files, message) => {
  const api = mockApi(() => json({}))
  renderAt('/import')

  fireEvent.change(screen.getByLabelText('DICOM-Dateien'), { target: { files } })
  await userEvent.click(screen.getByRole('button', { name: 'Importieren' }))

  expect((await screen.findByRole('alert')).textContent).toBe(message)
  expect(api).not.toHaveBeenCalled()
})

test('[REQ-015] the button is blocked during the upload', async () => {
  mockApi(() => new Promise<Response>(() => {}))
  renderAt('/import')

  await userEvent.upload(screen.getByLabelText('DICOM-Dateien'), file('a.dcm'))
  await userEvent.click(screen.getByRole('button', { name: 'Importieren' }))

  expect(await screen.findByText('Dateien werden importiert …')).toBeTruthy()
  expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Importieren' }).disabled).toBe(true)
})

test('[REQ-013] [REQ-015] a request refused by the web server is explained', async () => {
  mockApi(() => new Response('<html></html>', { status: 413, headers: { 'content-type': 'text/html' } }))
  renderAt('/import')

  await userEvent.upload(screen.getByLabelText('DICOM-Dateien'), file('a.dcm'))
  await userEvent.click(screen.getByRole('button', { name: 'Importieren' }))

  expect((await screen.findByRole('alert')).textContent).toBe(
    'Alle Dateien zusammen sind zu gross. Erlaubt sind höchstens 100 MB.',
  )
})
