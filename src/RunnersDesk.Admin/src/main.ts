import { createApp } from 'vue'
import './style.css'
import App from './App.vue'
import { applyToDocument, i18n } from './i18n'

applyToDocument()
createApp(App).use(i18n).mount('#app')
