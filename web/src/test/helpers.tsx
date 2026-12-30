import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { vi } from 'vitest'
import App from '../App'
import type { StudyPage, StudySummary } from '../api/client'

export function json(body: unknown, status = 200): Response {
  const contentType = status < 400 ? 'application/json' : 'application/problem+json'
  return new Response(JSON.stringify(body), { status, headers: { 'content-type': contentType } })
}

/** Replaces the network. The handler receives the requested path. */
export function mockApi(handler: (path: string, init?: RequestInit) => Response | Promise<Response>) {
  const mock = vi.fn(async (path: string, init?: RequestInit) => handler(path, init))
  vi.stubGlobal('fetch', mock)
  return mock
}

/** Renders the whole application at an address, as if the user had opened it. */
export const renderAt = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  )

export function studyPage(dates: (string | null)[], totalCount = dates.length, page = 1): StudyPage {
  const items = dates.map(
    (studyDate, index): StudySummary => ({
      id: index + 1,
      studyInstanceUid: `1.2.3.${index}`,
      patientPseudonym: 'a'.repeat(64),
      studyDate,
      modalities: ['CT'],
      bodyParts: ['CHEST'],
      seriesCount: 2,
      instanceCount: 6,
    }),
  )
  return { items, page, pageSize: 20, totalCount }
}
