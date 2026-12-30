import { readdirSync } from 'node:fs'
import { join } from 'node:path'
import { expect, test } from '@playwright/test'

const root = join(import.meta.dirname, '../..')
const valid = join(root, 'testdata/01-valid')
const pictures = join(root, 'docs/bilder')

test('pictures for the README', async ({ page }) => {
  await page.goto('/import')
  await page.getByLabel('DICOM-Dateien').setInputFiles(
    readdirSync(valid, { recursive: true, encoding: 'utf-8' })
      .filter((name) => name.endsWith('.dcm'))
      .map((name) => join(valid, name)),
  )
  await page.getByRole('button', { name: 'Importieren' }).click()
  await expect(page.getByText('36 eingelesen')).toBeVisible()

  await page.getByRole('link', { name: 'Zur Suche' }).click()
  await expect(page.getByText('8 Studien gefunden')).toBeVisible()
  await page.screenshot({ path: join(pictures, 'suche.png') })

  await page.getByRole('link', { name: 'Studie 10.03.2025 öffnen' }).click()
  await page.getByRole('button', { name: 'Instanzen anzeigen (3)' }).first().click()
  await expect(page.getByText('512 × 512')).toHaveCount(3)
  await page.screenshot({ path: join(pictures, 'studie.png') })
})
