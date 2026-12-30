import { screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { json, mockApi, renderAt, studyPage } from './test/helpers'

test.each(['/', '/import', '/studies/1', '/gibt-es-nicht'])('[REQ-015] the notice is visible on %s', (path) => {
  mockApi(() => json(studyPage([])))
  renderAt(path)

  expect(screen.getByText('Demo mit synthetischen Daten.')).toBeTruthy()
  expect(screen.getByText(/Kein Medizinprodukt/)).toBeTruthy()
})
