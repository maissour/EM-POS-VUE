import { request } from '@/lib/api/http'
import type {
  AuthResponse,
  ChangePasswordRequest,
  ForgotPasswordRequest,
  LoginRequest,
  RegisterRequest,
  ResetPasswordRequest,
  UserDto,
} from '@/types/auth'

/** Endpoints of Presentation/Controllers/AuthController.cs in the .NET backend. */
export const authService = {
  /** POST /api/auth/login: returns the access token; the refresh token arrives as an HttpOnly cookie. */
  login(credentials: LoginRequest, signal?: AbortSignal): Promise<AuthResponse> {
    return request<AuthResponse>('/api/auth/login', { method: 'POST', body: credentials, signal })
  },

  /**
   * POST /api/auth/register: a signed-in user creates an account (role USER). Does not log it in.
   * 409 if the email exists.
   */
  register(data: RegisterRequest, signal?: AbortSignal): Promise<UserDto> {
    return request<UserDto>('/api/auth/register', {
      method: 'POST',
      body: data,
      auth: true,
      signal,
    })
  },

  /** POST /api/auth/forgot-password: 202 when the link was sent, 404 when no account uses the email. */
  forgotPassword(data: ForgotPasswordRequest, signal?: AbortSignal): Promise<void> {
    return request<void>('/api/auth/forgot-password', { method: 'POST', body: data, signal })
  },

  /** POST /api/auth/reset-password: 204, or 400 when the link is invalid, used or expired. */
  resetPassword(data: ResetPasswordRequest, signal?: AbortSignal): Promise<void> {
    return request<void>('/api/auth/reset-password', { method: 'POST', body: data, signal })
  },

  /**
   * POST /api/auth/change-password (signed in): checks the current password, ends every session of the
   * user and starts a new one for this browser: returns a new access token and sets a new refresh cookie.
   */
  changePassword(data: ChangePasswordRequest, signal?: AbortSignal): Promise<AuthResponse> {
    return request<AuthResponse>('/api/auth/change-password', {
      method: 'POST',
      body: data,
      auth: true,
      signal,
    })
  },

  /** POST /api/auth/refresh: exchanges (and rotates) the refresh token cookie for a new access token. */
  refresh(): Promise<AuthResponse> {
    return request<AuthResponse>('/api/auth/refresh', { method: 'POST' })
  },

  /** POST /api/auth/logout: revokes the current session (or every session) and clears the cookie. */
  logout(allDevices = false): Promise<void> {
    const query = allDevices ? '?allDevices=true' : ''
    return request<void>(`/api/auth/logout${query}`, {
      method: 'POST',
      auth: true,
      retryOnUnauthorized: false,
    })
  },
}
