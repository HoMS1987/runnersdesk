import { createApp } from 'vue'
import './style.css'
import App from './App.vue'
import { registerPwa } from './pwa'

// The service worker lets the page start without the laptop after the first visit (Spec 6.6).
registerPwa()

createApp(App).mount('#app')
