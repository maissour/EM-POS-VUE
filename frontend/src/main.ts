import './style.css'
import './plugins/fontawesome'

import { createApp, watch } from 'vue'
import { createPinia } from 'pinia'

import App from './App.vue'
import { i18n } from './plugins/i18n'
import router from './router'
import { updateDocumentTitle } from './router/guards'
import { useAuthStore } from './stores/auth'

const app = createApp(App)

app.use(createPinia())
app.use(i18n)
app.use(router)

// Translate the browser tab title again when the language changes.
watch(i18n.global.locale, () => updateDocumentTitle(router.currentRoute.value))

app.config.errorHandler = (error, _instance, info) => {
  console.error(`[app] unhandled error (${info})`, error)
}

// If the session ends while a protected page is open (logout in another tab, refresh token revoked or
// expired), leave the page immediately instead of waiting for the next navigation.
const auth = useAuthStore()
watch(
  () => auth.isAuthenticated,
  (isAuthenticated) => {
    const route = router.currentRoute.value
    if (!isAuthenticated && route.matched.some((record) => record.meta.requiresAuth)) {
      void router.replace({ name: 'login' })
    }
  },
)

router.isReady().finally(() => app.mount('#app'))
