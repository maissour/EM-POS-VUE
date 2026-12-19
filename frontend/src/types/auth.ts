/** Mirrors Service.DTOs.UserDto from the .NET backend. */
export interface UserDto {
  id: number
  fullName: string
  email: string
  phoneNumber: string | null
  imgProfile: string | null
  roles: string[]
}

/** Role codes, as in the backend's Domain.Models.RoleCodes (they arrive in UserDto.roles). */
export const ROLES = {
  superAdmin: 'SUPERADMIN',
  admin: 'ADMIN',
  user: 'USER',
} as const

/** Roles that manage the shop's accounts (Settings > Create user). */
export const MANAGER_ROLES: readonly string[] = [ROLES.superAdmin, ROLES.admin]

/** Roles that see and edit every account (Settings > Users and Edit user). */
export const SUPER_ADMIN_ROLES: readonly string[] = [ROLES.superAdmin]

/** Every role, highest first (the order of the role pickers). */
export const ALL_ROLES = [ROLES.superAdmin, ROLES.admin, ROLES.user] as const

/** Mirrors Service.DTOs.AuthResponse (body of /api/auth/login and /api/auth/refresh). */
export interface AuthResponse {
  accessToken: string
  tokenType: string
  /** Lifetime of the access token, in seconds. */
  expiresIn: number
  /** UTC expiry of the access token (ISO 8601). */
  expiresAt: string
  user: UserDto
}

/** Mirrors Service.DTOs.LoginRequest. */
export interface LoginRequest {
  email: string
  password: string
  /** True: the refresh cookie survives a browser restart. False: it is deleted when the browser closes. */
  rememberMe: boolean
}

/** Mirrors Service.DTOs.RegisterRequest. */
export interface RegisterRequest {
  fullName: string
  email: string
  password: string
  phoneNumber: string | null
  /** National identity card number (NIN): 18 digits, or null. */
  nationalIdentityNumber: string | null
}

/** Mirrors Service.DTOs.ForgotPasswordRequest. */
export interface ForgotPasswordRequest {
  email: string
}

/** Mirrors Service.DTOs.ResetPasswordRequest. */
export interface ResetPasswordRequest {
  /** The token from the emailed link (?token=...). */
  token: string
  newPassword: string
}

/** Mirrors Service.DTOs.ChangePasswordRequest. */
export interface ChangePasswordRequest {
  currentPassword: string
  newPassword: string
}

/** Limits enforced by the backend (Service.DTOs.*Request / PasswordPolicy). */
export const AUTH_LIMITS = {
  emailMaxLength: 256,
  passwordMinLength: 8,
  passwordMaxLength: 128,
  fullNameMinLength: 2,
  fullNameMaxLength: 100,
  phoneMaxLength: 20,
  /** Digits of an Algerian national identity number (NIN). */
  ninDigits: 18,
  /** Room for the digits plus the spaces or dashes people type between groups. */
  ninMaxLength: 30,
  resetTokenMaxLength: 200,
} as const
