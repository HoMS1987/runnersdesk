import { fileURLToPath } from 'node:url'
import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'
import { about, documentFonts, passwordList } from '../../build/web/about.mts'

// The server listens on port 5080 by default (setting server:port in runnersdesk.toml); during development Vite forwards API and SignalR calls to it.
const server = 'http://localhost:5080'

// The admin interface is served from the root of the server; the timing app lives under /t/ (Spec 6.6).
export default defineConfig({
  base: '/',
  plugins: [
    vue(),
    // For the dialog "Über RunnersDesk". This page is delivered with the server, so it also lists the server's libraries.
    about({
      others: [passwordList(), documentFonts()],
      root: import.meta.dirname,
      serverAssets: fileURLToPath(new URL('../RunnersDesk.Server/obj/project.assets.json', import.meta.url)),
      desktopAssets: fileURLToPath(new URL('../RunnersDesk.Desktop/obj/project.assets.json', import.meta.url)),
    }),
  ],
  server: {
    // Fixed port: another one would silently break links and the dev proxy setup.
    port: 5173,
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
    // Translations for every mounted component
    setupFiles: ['src/test/setup.ts'],
  },
})
