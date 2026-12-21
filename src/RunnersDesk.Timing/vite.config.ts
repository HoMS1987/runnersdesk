import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vite'

// The server runs on port 5080 (runnersdesk.toml); during development Vite forwards API and SignalR calls to it.
const server = 'http://localhost:5080'

export default defineConfig({
  base: '/t/',
  plugins: [vue()],
  // The server publishes dist as wwwroot, so the app lands under /t/
  build: { outDir: 'dist/t', emptyOutDir: true },
  server: {
    port: 5174,
    strictPort: true,
    // Reachable from phones in the local network
    host: true,
    proxy: {
      '/api': server,
      '/hubs': { target: server, ws: true },
    },
  },
})
