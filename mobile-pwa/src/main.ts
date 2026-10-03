import { createApp } from 'vue'
import { createPinia } from 'pinia'
import App from './App.vue'
import router from './router'
import './style.css'
import { isStandaloneDisplay, normalizeLegacyPwaSourceUrl } from './services/devicePlatform'
normalizeLegacyPwaSourceUrl()
document.documentElement.dataset.displayMode = isStandaloneDisplay() ? 'standalone' : 'browser'
createApp(App).use(createPinia()).use(router).mount('#app')
