import { computed, ref } from 'vue'
import { defineStore } from 'pinia'

import { configureHttpAuth } from '@/lib/api/http'
import { isApiError } from '@/lib/api/errors'
import { authService } from '@/services/auth.service'
import type { AuthResponse, ChangePasswordRequest, LoginRequest, UserDto } from '@/types/auth'

/** Treat the access token as expired slightly early, to absorb clock drift and request latency. */
const EXPIRY_MARGIN_MS = 30_000

/**
 * Non-secret hint that a refresh cookie probably exists. It only avoids calling /refresh on every
 * page load for visitors who never logged in. It is NOT a credential: the HttpOnly cookie is.
 */
const SESSION_HINT_KEY = 'auth:has-session'
const BROADCAST_CHANNEL = 'auth'
const REFRESH_LOCK = 'auth:refresh'

export const useAuthStore = defineStore('auth', () => {
  // Kept in memory only (never localStorage/sessionStorage) so injected scripts cannot read it from storage.
  const accessToken = ref<string | null>(null)
  const accessTokenExpiresAt = ref<number | null>(null)
  const user = ref<UserDto | null>(null)

  const isAuthenticated = computed(() => accessToken.value !== null && user.value !== null)

  /** True when the signed-in user has at least one of the roles. */
  function hasAnyRole(roles: readonly string[]): boolean {
    return user.value?.roles.some((role) => roles.includes(role)) ?? false
  }

  let initialization: Promise<void> | null = null
  let pendingRefresh: Promise<boolean> | null = null

  const channel =
    typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel(BROADCAST_CHANNEL)
  channel?.addEventListener('message', (event: MessageEvent) => {
    // Another tab logged out: the session (cookie) is gone for this tab too.
    if (event.data === 'logout') {
      clearSession()
    }
  })

  function hasValidAccessToken(): boolean {
    return (
      accessToken.value !== null &&
      accessTokenExpiresAt.value !== null &&
      Date.now() < accessTokenExpiresAt.value - EXPIRY_MARGIN_MS
    )
  }

  function setSession(response: AuthResponse): void {
    if (!response?.accessToken || !response.user || !(response.expiresIn > 0)) {
      throw new Error('Malformed authentication response.')
    }

    accessToken.value = response.accessToken
    // Based on the relative lifetime, so a wrong client clock does not matter.
    accessTokenExpiresAt.value = Date.now() + response.expiresIn * 1000
    user.value = response.user
    setSessionHint(true)
  }

  function clearSession(): void {
    accessToken.value = null
    accessTokenExpiresAt.value = null
    user.value = null
    setSessionHint(false)
  }

  /**
   * Gets a new access token from the refresh token cookie. Concurrent calls share one request, and a
   * Web Lock serialises refreshes across tabs: the backend rotates the refresh token on every call and
   * treats a reused token as theft (revoking the whole session), so two tabs must never refresh at once.
   */
  function refresh(): Promise<boolean> {
    pendingRefresh ??= withCrossTabLock(async () => {
      try {
        setSession(await authService.refresh())
        return true
      } catch (error) {
        // 401/403: the session is over. Network errors: unknown, keep state and report failure.
        if (!isApiError(error) || error.kind === 'http') {
          clearSession()
        }
        return false
      }
    }).finally(() => {
      pendingRefresh = null
    })

    return pendingRefresh
  }

  /** Restores the session once per page load (the access token does not survive a reload). */
  function initialize(): Promise<void> {
    initialization ??= hasSessionHint() ? refresh().then(() => undefined) : Promise.resolve()
    return initialization
  }

  /** Used by the router guard: true when the user has (or could obtain) a valid access token. */
  async function ensureAuthenticated(): Promise<boolean> {
    await initialize()

    if (hasValidAccessToken()) {
      return true
    }

    if (accessToken.value === null && !hasSessionHint()) {
      return false
    }

    return refresh()
  }

  async function login(credentials: LoginRequest, signal?: AbortSignal): Promise<void> {
    const response = await authService.login(
      { ...credentials, email: credentials.email.trim() },
      signal,
    )
    setSession(response)
    initialization = Promise.resolve()
  }

  /**
   * Changes the password. The backend ends every session (other devices are signed out) and returns a
   * fresh session for this browser, which replaces the current one. Other tabs of this browser share the
   * new refresh cookie, so they recover on their next refresh.
   */
  async function changePassword(data: ChangePasswordRequest, signal?: AbortSignal): Promise<void> {
    setSession(await authService.changePassword(data, signal))
  }

  async function logout(allDevices = false): Promise<void> {
    try {
      await authService.logout(allDevices)
    } catch {
      // The local session is cleared anyway; the server-side session expires on its own.
    } finally {
      clearSession()
      channel?.postMessage('logout')
    }
  }

  configureHttpAuth({
    getAccessToken: () => accessToken.value,
    refresh,
    onSessionExpired: clearSession,
  })

  return {
    user,
    isAuthenticated,
    hasAnyRole,
    hasValidAccessToken,
    initialize,
    ensureAuthenticated,
    refresh,
    login,
    changePassword,
    logout,
  }
})

async function withCrossTabLock<T>(callback: () => Promise<T>): Promise<T> {
  if (typeof navigator !== 'undefined' && navigator.locks) {
    return navigator.locks.request(REFRESH_LOCK, callback)
  }
  return callback()
}

function hasSessionHint(): boolean {
  try {
    return localStorage.getItem(SESSION_HINT_KEY) === '1'
  } catch {
    return true // storage unavailable: try the refresh cookie anyway
  }
}

function setSessionHint(value: boolean): void {
  try {
    if (value) {
      localStorage.setItem(SESSION_HINT_KEY, '1')
    } else {
      localStorage.removeItem(SESSION_HINT_KEY)
    }
  } catch {
    // Storage unavailable (private mode, blocked site data): the hint is only an optimisation.
  }
}
