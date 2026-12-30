import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    // The browser only talks to this server, so no CORS rules are needed. The E2E tests set another API_URL.
    proxy: { '/api': process.env.API_URL ?? 'http://localhost:5184' },
  },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.test.{ts,tsx}'],
    setupFiles: ['src/test/setup.ts'],
    // The traceability check reads the JSON file.
    reporters: ['default', 'json'],
    outputFile: { json: '../artifacts/test-results/frontend.json' },
  },
})
