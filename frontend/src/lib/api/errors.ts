/** RFC 7807 problem details, as returned by the ASP.NET Core backend. */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  /** Validation errors (ValidationProblemDetails), keyed by property name. */
  errors?: Record<string, string[]>
}

export type ApiErrorKind = 'http' | 'network' | 'timeout'

export class ApiError extends Error {
  readonly kind: ApiErrorKind
  /** HTTP status code, or 0 when no response was received. */
  readonly status: number
  readonly problem: ProblemDetails | null
  /** Seconds to wait before retrying (from the Retry-After header on 429 responses). */
  readonly retryAfterSeconds: number | null

  constructor(
    kind: ApiErrorKind,
    message: string,
    options: {
      status?: number
      problem?: ProblemDetails | null
      retryAfterSeconds?: number | null
    } = {},
  ) {
    super(message)
    this.name = 'ApiError'
    this.kind = kind
    this.status = options.status ?? 0
    this.problem = options.problem ?? null
    this.retryAfterSeconds = options.retryAfterSeconds ?? null
  }

  get isUnauthorized(): boolean {
    return this.kind === 'http' && this.status === 401
  }

  /** Validation messages for one field, matched case-insensitively ("Email" / "email"). */
  fieldErrors(field: string): string[] {
    const errors = this.problem?.errors
    if (!errors) return []
    const key = Object.keys(errors).find((k) => k.toLowerCase() === field.toLowerCase())
    return key ? (errors[key] ?? []) : []
  }
}

export function isApiError(error: unknown): error is ApiError {
  return error instanceof ApiError
}
