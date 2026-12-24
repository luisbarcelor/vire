import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    // Send API calls to the local .NET app during development.
    proxy: { '/api': 'http://localhost:5043' },
  },
  test: {
    environment: 'jsdom',
    globals: true,
  },
})
