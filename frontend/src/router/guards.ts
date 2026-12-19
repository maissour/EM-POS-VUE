import type {
  NavigationGuardWithThis,
  NavigationHookAfter,
  RouteLocationNormalized,
} from 'vue-router'

import { t } from '@/plugins/i18n'
import { useAuthStore } from '@/stores/auth'

const CHUNK_RELOAD_KEY = 'router:chunk-reload'

/**
 * Access control for every navigation.
 * - Restores the session from the refresh cookie on the first navigation (the access token lives in
 *   memory, so it is lost on reload).
 * - requiresAuth routes: anonymous users go to /unauthorized; an expired access token is refreshed first.
 * - guestOnly routes (login): logged-in users go to /home.
 * - roles routes: signed-in users without one of the roles go to /forbidden.
 * - Fails closed: if checking the session throws, protected pages are not shown.
 */
export const authGuard: NavigationGuardWithThis<undefined> = async (to) => {
  const requiresAuth = to.matched.some((record) => record.meta.requiresAuth)
  const guestOnly = to.matched.some((record) => record.meta.guestOnly)

  if (!requiresAuth && !guestOnly) {
    return true
  }

  const auth = useAuthStore()

  let authenticated = false
  try {
    authenticated = await auth.ensureAuthenticated()
  } catch {
    authenticated = false
  }

  if (requiresAuth && !authenticated) {
    return { name: 'unauthorized', replace: true }
  }

  if (guestOnly && authenticated) {
    return { name: 'home', replace: true }
  }

  // Role-restricted pages: every matched record's roles must be satisfied. The backend checks again.
  const allowed = to.matched.every(
    (record) => !record.meta.roles || auth.hasAnyRole(record.meta.roles),
  )
  if (!allowed) {
    return { name: 'forbidden', replace: true }
  }

  return true
}

export const titleGuard: NavigationHookAfter = (to: RouteLocationNormalized, _from, failure) => {
  if (failure) return

  updateDocumentTitle(to)

  // A navigation succeeded: allow another automatic reload if a later deployment breaks chunks again.
  try {
    sessionStorage.removeItem(CHUNK_RELOAD_KEY)
  } catch {
    // ignore
  }
}

/** "<page> | <app>" in the current language (also called again when the language changes). */
export function updateDocumentTitle(route: RouteLocationNormalized): void {
  const key = [...route.matched].reverse().find((record) => record.meta.title)?.meta.title
  const appName = t('app.name')
  document.title = key ? `${t(`titles.${key}`)} | ${appName}` : appName
}

/**
 * After a new deployment, lazily loaded page chunks of the old build no longer exist and the dynamic
 * import fails. Reload the target URL once to fetch the new build instead of leaving a blank page.
 */
export function chunkLoadErrorHandler(error: unknown, to: RouteLocationNormalized): void {
  const message = error instanceof Error ? error.message : String(error)
  const isChunkError =
    /Failed to fetch dynamically imported module|Importing a module script failed|error loading dynamically imported module/i.test(
      message,
    )

  if (!isChunkError) {
    console.error('[router] navigation error', error)
    return
  }

  try {
    if (sessionStorage.getItem(CHUNK_RELOAD_KEY) === to.fullPath) {
      return // already reloaded once for this URL: avoid a reload loop
    }
    sessionStorage.setItem(CHUNK_RELOAD_KEY, to.fullPath)
  } catch {
    return
  }

  window.location.assign(to.fullPath)
}
