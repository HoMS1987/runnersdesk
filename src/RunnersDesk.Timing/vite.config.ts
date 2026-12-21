import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

// The server listens on port 5080 by default (setting server:port in runnersdesk.toml); during development Vite forwards API and SignalR calls to it.
const server = 'http://localhost:5080'

// The timing app for phones is served under /t/ (Spec 6.6), so asset URLs must start with it.
export default defineConfig({
  base: '/t/',
  plugins: [vue()],
  // The server publishes dist as wwwroot, so the app lands under /t/
  build: { outDir: 'dist/t', emptyOutDir: true },
  server: {
    // Fixed port: another one would silently break links and the dev proxy setup.
    port: 5174,
    strictPort: true,
    // Reachable from phones in the local network
    host: true,
    // API and SignalR calls (ws: true) go to the real server, so the page behaves like in production.
    proxy: {
      '/api': server,
      '/hubs': { target: server, ws: true },
    },
  },
  test: {
    // Components need a DOM; jsdom provides one without a browser
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
    // IndexedDB for the event store tests
    setupFiles: ['src/test/setup.ts'],
  },
})
