import { defineConfig } from '@playwright/test'
import { apiUrl } from './e2e/global-setup.ts'

const webUrl = 'http://localhost:5174'

export default defineConfig({
  testDir: 'e2e',
  // One after the other, because all tests share one database.
  workers: 1,
  // The traceability check reads the JSON file.
  reporter: [['list'], ['json', { outputFile: '../artifacts/test-results/e2e.json' }]],
  forbidOnly: !!process.env.CI,
  globalSetup: './e2e/global-setup.ts',
  use: { baseURL: webUrl, locale: 'de-CH', screenshot: 'only-on-failure' },
  webServer: {
    command: 'node node_modules/vite/bin/vite.js --port 5174',
    url: webUrl,
    env: { API_URL: apiUrl },
  },
})
