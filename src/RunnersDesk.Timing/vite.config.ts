import { fileURLToPath } from 'node:url'
import vue from '@vitejs/plugin-vue'
import { VitePWA } from 'vite-plugin-pwa'
import { defineConfig } from 'vitest/config'
import { about, aboutFileNames } from '../../build/web/about.mts'

// The server listens on port 5080 by default (setting server:port in runnersdesk.toml); during development Vite forwards API and SignalR calls to it.
const server = 'http://localhost:5080'

/**
 * Packages whose code Vite does not see as an import: the parts of Workbox in the generated service worker, the loader
 * around it, and the code that registers it. A browser test compares the parts of Workbox with the built file.
 */
const serviceWorkerPackages = [
  'workbox-core',
  'workbox-precaching',
  'workbox-routing',
  'workbox-strategies',
  '@trickfilm400/rollup-plugin-off-main-thread',
  'vite-plugin-pwa',
]

// The timing app for phones is served under /t/ (Spec 6.6), so asset URLs must start with it.
// `vite build --mode app` builds the same page for the Android app (ADR 0018): relative asset URLs, because
// Capacitor serves the folder from the root of http://localhost, and no service worker, because the app carries
// its page inside the package and starts without the server anyway.
export default defineConfig(({ mode }) => ({
  base: mode === 'app' ? './' : '/t/',
  plugins: [
    vue(),
    // For the dialog "Über RunnersDesk"; the version also goes into the log on the phone.
    about({
      root: import.meta.dirname,
      packages: mode === 'app' ? ['@capacitor/android'] : serviceWorkerPackages,
      androidReport: mode === 'app' ? fileURLToPath(new URL('./android/app/build/reports/dependency-license/index.json', import.meta.url)) : undefined,
    }),
    // Caches the app shell so the page opens without the server after the first visit (Spec 6.6).
    VitePWA({
      // 'prompt': a new version never replaces the running page; the app only shows a hint, because a
      // reload during timing could lose a recorded time.
      registerType: 'prompt',
      // Registration lives in src/pwa.ts so it can report its state to the screen.
      injectRegister: false,
      // Lets helpers install the page where it comes over HTTPS. Optional: everything also works in a browser tab.
      manifest: {
        // Fixed identity, so a later change of start_url does not turn into a second installed app.
        id: '/t/',
        name: 'RunnersDesk Zeitnahme',
        // Shown under the icon; "RunnersDesk" alone is the name of the Android app.
        short_name: 'Zeitnahme',
        lang: 'de',
        start_url: '/t/',
        scope: '/t/',
        display: 'standalone',
        theme_color: '#14206B',
        background_color: '#14206B',
        icons: [
          { src: 'icon-192.png', sizes: '192x192', type: 'image/png' },
          { src: 'icon-512.png', sizes: '512x512', type: 'image/png' },
          // Android cuts this one to the launcher's shape, so the mark keeps a wide margin.
          { src: 'icon-maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
      scope: '/t/',
      base: '/t/',
      strategies: 'generateSW',
      workbox: {
        // Licence and libraries must be readable without the server as well.
        globPatterns: ['**/*.{js,css,html}', ...aboutFileNames],
        // Any page navigation under /t/ is answered with the cached shell, also when offline.
        navigateFallback: '/t/index.html',
        // API and SignalR calls must always reach the server and never receive the shell.
        navigateFallbackDenylist: [/^\/api\//, /^\/hubs\//],
      },
      // A development worker would cache changing files and hide edits.
      devOptions: { enabled: false },
      // Keeps the virtual module (src/pwa.ts imports it) but generates no worker for the Android app.
      disable: mode === 'app',
    }),
  ],
  // The server publishes dist as wwwroot, so the app lands under /t/; Capacitor copies dist-app into the APK.
  build: mode === 'app' ? { outDir: 'dist-app', emptyOutDir: true } : { outDir: 'dist/t', emptyOutDir: true },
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
    // IndexedDB for the event store tests and translations for every mounted component
    setupFiles: ['src/test/setup.ts'],
    // The virtual module only exists inside the plugin's build; tests get a small stub instead.
    alias: {
      'virtual:pwa-register': fileURLToPath(new URL('./src/test/pwa-register-stub.ts', import.meta.url)),
    },
  },
}))
