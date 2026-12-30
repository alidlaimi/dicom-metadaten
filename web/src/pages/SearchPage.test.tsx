import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { json, mockApi, renderAt, studyPage } from '../test/helpers'

test('[REQ-015] shows loading first and then the studies', async () => {
  mockApi(() => json(studyPage(['2025-03-10', null])))
  renderAt('/')

  expect(screen.getByText('Wird geladen …')).toBeTruthy()
  expect(await screen.findByText('2 Studien gefunden')).toBeTruthy()
  expect(screen.getByRole('link', { name: 'Studie 10.03.2025 öffnen' })).toBeTruthy()
  expect(screen.getByRole('link', { name: 'Studie ohne Datum öffnen' })).toBeTruthy()
  expect(screen.queryByText('Wird geladen …')).toBeNull()
})

test('[REQ-005] [REQ-015] filters from the URL fill the fields and reach the API', async () => {
  const api = mockApi(() => json(studyPage([])))
  renderAt('/?modality=MR&bodyPart=HEAD&dateFrom=2025-01-01&dateTo=2025-12-31&page=2&unknown=x')

  expect(await screen.findByText(/Keine Studien gefunden/)).toBeTruthy()
  expect(screen.getByLabelText<HTMLInputElement>('Modalität').value).toBe('MR')
  expect(screen.getByLabelText<HTMLInputElement>('Körperregion').value).toBe('HEAD')
  expect(screen.getByLabelText<HTMLInputElement>('Datum von').value).toBe('2025-01-01')
  expect(screen.getByLabelText<HTMLInputElement>('Datum bis').value).toBe('2025-12-31')
  expect(api.mock.calls[0][0]).toBe(
    '/api/studies?modality=MR&bodyPart=HEAD&dateFrom=2025-01-01&dateTo=2025-12-31&page=2',
  )
})

test('[REQ-012] [REQ-015] paging keeps the filter, a new search starts on page 1', async () => {
  const api = mockApi((path) => json(studyPage(['2025-03-10'], 45, path.includes('page=2') ? 2 : 1)))
  const user = userEvent.setup()
  renderAt('/?modality=CT')

  await user.click(await screen.findByRole('button', { name: 'Nächste Seite' }))
  expect(await screen.findByText('Seite 2 von 3')).toBeTruthy()
  expect(api.mock.lastCall?.[0]).toBe('/api/studies?modality=CT&page=2')

  await user.type(screen.getByLabelText('Körperregion'), 'CHEST{Enter}')
  await waitFor(() => expect(api.mock.lastCall?.[0]).toBe('/api/studies?modality=CT&bodyPart=CHEST'))
})

test('[REQ-015] a slow old answer does not replace a newer one', async () => {
  // This mock ignores the cancellation on purpose: the old answer really arrives late.
  let answerSlowly: (response: Response) => void = () => {}
  mockApi((path) =>
    path.includes('modality=CT')
      ? new Promise<Response>((resolve) => { answerSlowly = resolve })
      : json(studyPage(['2026-02-27'])),
  )
  const user = userEvent.setup()
  renderAt('/?modality=CT')

  await user.clear(screen.getByLabelText('Modalität'))
  await user.type(screen.getByLabelText('Modalität'), 'MR{Enter}')
  expect(await screen.findByText('1 Studie gefunden')).toBeTruthy()

  answerSlowly(json(studyPage(['2020-01-01', '2020-01-02'])))
  await new Promise((resolve) => setTimeout(resolve, 50))
  expect(screen.getByText('1 Studie gefunden')).toBeTruthy()
  expect(screen.queryByText('2 Studien gefunden')).toBeNull()
})

test('[REQ-015] an empty database leads to the import', async () => {
  mockApi(() => json(studyPage([])))
  renderAt('/')

  expect(await screen.findByText(/Noch keine Studien gespeichert/)).toBeTruthy()
  expect(screen.getByRole('link', { name: 'Dateien importieren' }).getAttribute('href')).toBe('/import')
})

test.each([
  ['no connection', () => Promise.reject(new TypeError('Failed to fetch'))],
  ['error of the proxy', () => new Response('', { status: 500 })],
])('[REQ-015] API not reachable (%s): message and retry', async (_, fail) => {
  let isDown = true
  mockApi(() => (isDown ? fail() : json(studyPage(['2025-03-10']))))
  renderAt('/')

  expect((await screen.findByRole('alert')).textContent).toContain('Die API ist nicht erreichbar')
  isDown = false
  await userEvent.click(screen.getByRole('button', { name: 'Erneut versuchen' }))
  expect(await screen.findByText('1 Studie gefunden')).toBeTruthy()
})

test('[REQ-015] an unexpected error of the API has its own message', async () => {
  mockApi(() => json({ title: 'An unexpected error occurred.' }, 500))
  renderAt('/')

  expect((await screen.findByRole('alert')).textContent).toContain('unerwarteter Fehler')
})

test('[REQ-013] [REQ-015] an invalid filter is explained in German', async () => {
  mockApi(() => json({ errors: { dateFrom: ['dateFrom must not be after dateTo.'], page: ['The value is not valid.'] } }, 400))
  renderAt('/?dateFrom=2025-02-01&dateTo=2025-01-01&page=x')

  const alert = await screen.findByRole('alert')
  expect(alert.textContent).toContain('«Datum von» darf nicht nach «Datum bis» liegen.')
  expect(alert.textContent).toContain('Ungültige Eingabe im Feld «Seite».')
})
