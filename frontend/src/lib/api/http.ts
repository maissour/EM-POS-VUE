import { ApiError, type ProblemDetails } from './errors'

/**
 * Base URL of the .NET API. Empty in development: requests go to the Vite dev server, which proxies
 * /api/* to the backend (see vite.config.ts). Set VITE_API_BASE_URL for other deployments.
 */
const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').trim().replace(/\/+$/, '')
const DEFAULT_TIMEOUT_MS = 15_000

type HttpMethod = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'

export interface RequestOptions {
  method?: HttpMethod
  body?: unknown
  /** Attach the in-memory access token as a Bearer header. */
  auth?: boolean
  /** On 401, refresh the access token once and replay the request. Defaults to `auth`. */
  retryOnUnauthorized?: boolean
  signal?: AbortSignal
  timeoutMs?: number
}

/** Provided by the auth store, so this module never stores or persists tokens itself. */
interface AuthHooks {
  getAccessToken: () => string | null
  refresh: () => Promise<boolean>
  onSessionExpired: () => void
}

let authHooks: AuthHooks | null = null

export function configureHttpAuth(hooks: AuthHooks): void {
  authHooks = hooks
}

export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  // Only relative API paths: an absolute URL could leak the bearer token to another host.
  if (!path.startsWith('/') || path.startsWith('//')) {
    throw new Error(`API path must be relative to the API base URL: ${path}`)
  }

  let response = await send(path, options)

  const retry = options.retryOnUnauthorized ?? options.auth ?? false
  if (response.status === 401 && retry && authHooks) {
    if (await authHooks.refresh()) {
      response = await send(path, options)
    } else {
      authHooks.onSessionExpired()
    }
  }

  if (!response.ok) {
    throw await toApiError(response)
  }

  if (response.status === 204) {
    return undefined as T
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (contentType.includes('json')) {
    return (await response.json()) as T
  }

  return undefined as T
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const headers = new Headers({ Accept: 'application/json' })

  if (options.body !== undefined) {
    headers.set('Content-Type', 'application/json')
  }

  if (options.auth) {
    const token = authHooks?.getAccessToken()
    if (token) {
      headers.set('Authorization', `Bearer ${token}`)
    }
  }

  const timeout = AbortSignal.timeout(options.timeoutMs ?? DEFAULT_TIMEOUT_MS)
  const signal = options.signal ? AbortSignal.any([options.signal, timeout]) : timeout

  try {
    return await fetch(`${API_BASE_URL}${path}`, {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      // Needed for the HttpOnly refresh token cookie (scoped to /api/auth by the backend).
      credentials: 'include',
      cache: 'no-store',
      signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'TimeoutError') {
      throw new ApiError('timeout', 'The server took too long to respond.')
    }
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error // cancelled by the caller: not an API failure
    }
    throw new ApiError('network', 'Unable to reach the server.')
  }
}

async function toApiError(response: Response): Promise<ApiError> {
  let problem: ProblemDetails | null = null

  if ((response.headers.get('content-type') ?? '').includes('json')) {
    try {
      problem = (await response.json()) as ProblemDetails
    } catch {
      problem = null
    }
  }

  const retryAfter = Number.parseInt(response.headers.get('retry-after') ?? '', 10)

  return new ApiError(
    'http',
    problem?.detail ?? problem?.title ?? `Request failed (${response.status}).`,
    {
      status: response.status,
      problem,
      retryAfterSeconds: Number.isFinite(retryAfter) ? retryAfter : null,
    },
  )
}
