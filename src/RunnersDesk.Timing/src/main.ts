import { createApp } from 'vue'
import './style.css'
import App from './App.vue'
import { applyToDocument, i18n } from './i18n'
import { registerPwa } from './pwa'

// The service worker lets the page start without the server after the first visit (Spec 6.6).
registerPwa()

applyToDocument()
createApp(App).use(i18n).mount('#app')
