import { readdirSync } from 'node:fs'
import { join } from 'node:path'
import { expect, type Page, test } from '@playwright/test'

const testData = join(import.meta.dirname, '../../testdata')

const filesOf = (folder: string) =>
  readdirSync(join(testData, folder), { recursive: true, encoding: 'utf-8' })
    .filter((name) => name.endsWith('.dcm'))
    .map((name) => join(testData, folder, name))

async function importFiles(page: Page, files: string[]) {
  await page.goto('/import')
  await page.getByLabel('DICOM-Dateien').setInputFiles(files)
  await page.getByRole('button', { name: 'Importieren' }).click()
}

test('[REQ-001] [REQ-010] [REQ-012] [REQ-015] import, search and detail', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByText('Kein Medizinprodukt')).toBeVisible()
  // Also proves that the database of these tests starts empty.
  await expect(page.getByText('Noch keine Studien gespeichert')).toBeVisible()
  await page.getByRole('link', { name: 'Dateien importieren' }).click()

  await page.getByLabel('DICOM-Dateien').setInputFiles([
    ...filesOf('01-valid/study-01/series-1'),
    join(testData, '02-faulty/missing-patient-id.dcm'),
  ])
  await page.getByRole('button', { name: 'Importieren' }).click()
  await expect(page.getByText('3 eingelesen, 0 übersprungen, 1 abgelehnt')).toBeVisible()
  await expect(page.getByRole('row', { name: /missing-patient-id\.dcm/ })).toContainText('Pflicht-Tag fehlt: PatientID')

  await page.getByRole('link', { name: 'Zur Suche' }).click()
  await page.getByLabel('Modalität').fill('CT')
  await page.getByLabel('Körperregion').fill('CHEST')
  await page.getByRole('button', { name: 'Suchen' }).click()
  await expect(page.getByText('1 Studie gefunden')).toBeVisible()
  await expect(page).toHaveURL('/?modality=CT&bodyPart=CHEST')

  await page.getByRole('link', { name: 'Studie 10.03.2025 öffnen' }).click()
  await expect(page.getByRole('heading', { name: 'Serien (1)' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'CT, CHEST' })).toBeVisible()
  await page.getByRole('button', { name: 'Instanzen anzeigen (3)' }).click()
  await expect(page.getByText('512 × 512')).toHaveCount(3)

  await page.getByRole('link', { name: 'Zurück zur Suche' }).click()
  await expect(page).toHaveURL('/?modality=CT&bodyPart=CHEST')
})

test('[REQ-003] [REQ-015] the same files are skipped the second time', async ({ page }) => {
  const files = filesOf('01-valid/study-02/series-1')
  await importFiles(page, files)
  await expect(page.getByText('2 eingelesen, 0 übersprungen, 0 abgelehnt')).toBeVisible()

  await importFiles(page, files)
  await expect(page.getByText('0 eingelesen, 2 übersprungen, 0 abgelehnt')).toBeVisible()
  await expect(page.getByText('Instanz ist bereits gespeichert')).toHaveCount(2)
})

test('[REQ-005] [REQ-015] search by keyboard, back button and reload', async ({ page }) => {
  await importFiles(page, [...filesOf('01-valid/study-06/series-1'), ...filesOf('01-valid/study-07/series-1')])
  await expect(page.getByText('4 eingelesen')).toBeVisible()

  await page.goto('/')
  await expect(page.getByText(/Studien gefunden/)).toBeVisible()
  await page.getByLabel('Modalität').focus()
  await page.keyboard.type('MR')
  await page.keyboard.press('Tab')
  await expect(page.getByLabel('Körperregion')).toBeFocused()
  await page.keyboard.type('HEAD')
  await page.keyboard.press('Tab')
  await expect(page.getByLabel('Datum von')).toBeFocused()
  await page.getByLabel('Datum von').fill('2026-01-01')
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL('/?modality=MR&bodyPart=HEAD&dateFrom=2026-01-01')
  await expect(page.getByText('1 Studie gefunden')).toBeVisible()

  await page.reload()
  await expect(page.getByLabel('Körperregion')).toHaveValue('HEAD')
  await expect(page.getByText('1 Studie gefunden')).toBeVisible()

  await page.goBack()
  await expect(page).toHaveURL('/')
  await expect(page.getByLabel('Körperregion')).toHaveValue('')
  await expect(page.getByRole('link', { name: 'Studie 14.05.2026 öffnen' })).toBeVisible()
})
