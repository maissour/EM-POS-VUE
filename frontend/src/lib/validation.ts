import { t } from '@/plugins/i18n'
import { AUTH_LIMITS } from '@/types/auth'

/**
 * Client-side checks only: they give instant feedback, the backend validates again.
 * Messages are translated when the check runs (current language).
 */

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
/** Digits, spaces and + ( ) - . as accepted by .NET's [Phone] attribute, with at least 6 digits. */
const PHONE_PATTERN = /^\+?[\d\s().-]+$/

/** Mirrors Service.DTOs.PasswordPolicy. Labels: passwordRules.<id> in the language files. */
export const PASSWORD_RULES = [
  { id: 'length', test: (value: string) => value.length >= AUTH_LIMITS.passwordMinLength },
  { id: 'lower', test: (value: string) => /[a-z]/.test(value) },
  { id: 'upper', test: (value: string) => /[A-Z]/.test(value) },
  { id: 'digit', test: (value: string) => /\d/.test(value) },
] as const

export function validateEmail(value: string): string[] {
  const email = value.trim()
  if (!email) return [t('validation.emailRequired')]
  if (email.length > AUTH_LIMITS.emailMaxLength || !EMAIL_PATTERN.test(email)) {
    return [t('validation.emailInvalid')]
  }
  return []
}

/** For sign-in: only presence and length (the stored password may predate the current policy). */
export function validatePasswordPresent(value: string): string[] {
  if (!value) return [t('validation.passwordRequired')]
  if (value.length > AUTH_LIMITS.passwordMaxLength) {
    return [t('validation.passwordMaxLength', { max: AUTH_LIMITS.passwordMaxLength })]
  }
  return []
}

/** For new passwords: the full policy. */
export function validateNewPassword(value: string): string[] {
  if (!value) return [t('validation.passwordRequired')]
  if (value.length > AUTH_LIMITS.passwordMaxLength) {
    return [t('validation.passwordMaxLength', { max: AUTH_LIMITS.passwordMaxLength })]
  }
  return PASSWORD_RULES.every((rule) => rule.test(value)) ? [] : [t('validation.passwordPolicy')]
}

export function validatePasswordConfirmation(password: string, confirmation: string): string[] {
  if (!confirmation) return [t('validation.confirmRequired')]
  return password === confirmation ? [] : [t('validation.passwordMismatch')]
}

export function validateFullName(value: string): string[] {
  const name = value.trim()
  if (!name) return [t('validation.fullNameRequired')]
  if (name.length < AUTH_LIMITS.fullNameMinLength) {
    return [t('validation.fullNameMinLength', { min: AUTH_LIMITS.fullNameMinLength })]
  }
  if (name.length > AUTH_LIMITS.fullNameMaxLength) {
    return [t('validation.fullNameMaxLength', { max: AUTH_LIMITS.fullNameMaxLength })]
  }
  return []
}

/** Optional field: empty is valid. */
export function validatePhone(value: string): string[] {
  const phone = value.trim()
  if (!phone) return []
  const digits = phone.replace(/\D/g, '').length
  if (phone.length > AUTH_LIMITS.phoneMaxLength || !PHONE_PATTERN.test(phone) || digits < 6) {
    return [t('validation.phoneInvalid')]
  }
  return []
}

/**
 * Optional field: empty is valid. Otherwise the national identity number (NIN) must have exactly
 * AUTH_LIMITS.ninDigits digits; spaces and dashes between groups are allowed.
 */
export function validateNationalId(value: string): string[] {
  const nin = value.trim()
  if (!nin) return []
  if (!/^[\d\s-]+$/.test(nin) || nin.replace(/\D/g, '').length !== AUTH_LIMITS.ninDigits) {
    return [t('validation.ninInvalid', { n: AUTH_LIMITS.ninDigits })]
  }
  return []
}
