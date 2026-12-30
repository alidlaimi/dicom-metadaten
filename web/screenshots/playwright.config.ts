import { defineConfig } from '@playwright/test'
import base from '../playwright.config.ts'

/** Takes the pictures for README.md with the same separate database as the E2E tests. */
export default defineConfig({
  ...base,
  testDir: '.',
  testMatch: 'readme.shots.ts',
  globalSetup: '../e2e/global-setup.ts',
  // Not the JSON file: it would replace the results of the E2E tests.
  reporter: 'list',
  webServer: { ...base.webServer, cwd: '..' } as typeof base.webServer,
  use: {
    ...base.use,
    viewport: { width: 1100, height: 760 },
    deviceScaleFactor: 1.5,
    locale: 'de-CH',
    // The date fields follow the language of the browser, not the one of the page.
    launchOptions: { args: ['--lang=de-CH'], env: { ...process.env, LANGUAGE: 'de_CH' } as Record<string, string> },
  },
})
