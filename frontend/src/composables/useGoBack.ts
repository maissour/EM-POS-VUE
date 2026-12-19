import { useRouter, type RouteLocationRaw } from 'vue-router'

/**
 * "Go back" that stays inside the app: uses the history entry recorded by Vue Router when there is
 * one, otherwise navigates to a safe fallback (never back to an external site).
 */
export function useGoBack(fallback: () => RouteLocationRaw) {
  const router = useRouter()

  return function goBack(): void {
    const state = window.history.state as { back?: unknown } | null
    if (typeof state?.back === 'string') {
      router.back()
    } else {
      void router.replace(fallback())
    }
  }
}
