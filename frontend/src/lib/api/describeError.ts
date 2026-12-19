import { t } from '@/plugins/i18n'

import { isApiError } from './errors'

export interface ErrorMessage {
  title: string
  message: string
}

/**
 * Message for failures that are the same on every form: network, timeout, blocked origin, server error.
 * Messages are in the current language. Returns null for statuses the form must handle itself (400, 401, 404, 409, 429...).
 */
export function describeCommonError(error: unknown, fallbackTitle: string): ErrorMessage | null {
  if (!isApiError(error)) {
    return { title: fallbackTitle, message: t('errors.generic') }
  }

  // 502/503/504: a proxy (the Vite dev server, or nginx/IIS in production) could not reach the API.
  if (error.kind === 'network' || [502, 503, 504].includes(error.status)) {
    return {
      title: t('errors.serverUnreachableTitle'),
      message: t('errors.serverUnreachable'),
    }
  }

  if (error.kind === 'timeout') {
    return {
      title: t('errors.timeoutTitle'),
      message: t('errors.timeout'),
    }
  }

  if (error.status === 403) {
    return { title: t('errors.blockedTitle'), message: t('errors.blocked') }
  }

  if (error.status >= 500) {
    return {
      title: fallbackTitle,
      message: t('errors.serverError'),
    }
  }

  return null
}

/** True when the request was cancelled by the page itself (e.g. the user navigated away). */
export function isAbortError(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError'
}
