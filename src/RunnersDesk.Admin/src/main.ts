import { createApp } from 'vue'
import '@fontsource-variable/archivo/wght.css'
import './style.css'
import App from './App.vue'
import { applyToDocument, i18n } from './i18n'
import { createAppRouter } from './router'
import { applyStoredTheme } from './theme'

applyToDocument()
applyStoredTheme()
createApp(App).use(i18n).use(createAppRouter()).mount('#app')
