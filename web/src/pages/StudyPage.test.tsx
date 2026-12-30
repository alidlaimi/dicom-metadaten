import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import type { InstanceSummary, StudyDetail } from '../api/client'
import { json, mockApi, renderAt } from '../test/helpers'

const study: StudyDetail = {
  id: 7,
  studyInstanceUid: '1.2.3',
  patientPseudonym: 'abc123',
  studyDate: '2025-03-10',
  series: [
    { id: 11, seriesInstanceUid: '1.2.3.4', modality: 'CT', bodyPartExamined: 'CHEST', manufacturer: 'Synthetic CT Works', instanceCount: 1 },
    { id: 12, seriesInstanceUid: '1.2.3.6', modality: 'MR', bodyPartExamined: null, manufacturer: null, instanceCount: 2 },
  ],
}
const instances: InstanceSummary[] = [{ id: 1, sopInstanceUid: '1.2.3.4.5', rows: 512, columns: 256, sliceThickness: null }]

test('[REQ-012] [REQ-015] shows the study and loads instances on request', async () => {
  const api = mockApi((path) => json(path === '/api/studies/7' ? study : instances))
  renderAt('/studies/7')

  expect(await screen.findByText('10.03.2025')).toBeTruthy()
  // Modality and body part, but no number that looks like the DICOM SeriesNumber.
  expect(screen.getAllByRole('heading', { level: 3 }).map((heading) => heading.textContent)).toEqual([
    'CT, CHEST',
    'MR, ohne Körperregion',
  ])
  expect(api).toHaveBeenCalledTimes(1)

  await userEvent.click(screen.getByRole('button', { name: 'Instanzen anzeigen (1)' }))
  expect(await screen.findByText('1.2.3.4.5')).toBeTruthy()
  expect(screen.getByText('512 × 256')).toBeTruthy()
  expect(api.mock.lastCall?.[0]).toBe('/api/series/11/instances')
})

test('[REQ-012] [REQ-015] an unknown study gives a clear message', async () => {
  mockApi(() => json({ status: 404 }, 404))
  renderAt('/studies/999')

  expect((await screen.findByRole('alert')).textContent).toBe('Dieser Eintrag wurde nicht gefunden.')
})
