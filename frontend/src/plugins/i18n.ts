import { createI18n } from 'vue-i18n'

import ar from './languages/ar.json'
import en from './languages/en.json'
import fr from './languages/fr.json'

/**
 * Translations (vue-i18n, Composition API mode).
 *
 * - Texts live in ./languages/<code>.json; en.json is the reference: fr.json and ar.json must have the
 *   same keys (a missing key falls back to English).
 * - In components: `const { t } = useI18n()` then `t('login.title')`.
 * - Outside components (validation, router): `import { t } from '@/plugins/i18n'`.
 * - The chosen language is saved in localStorage; the first visit follows the browser language.
 * - Arabic switches the whole page to right-to-left (<html dir="rtl">).
 */
export type MessageSchema = typeof en

declare module 'vue-i18n' {
  // Editor autocompletion of t('...') keys from en.json.
  // eslint-disable-next-line @typescript-eslint/no-empty-object-type
  export interface DefineLocaleMessage extends MessageSchema {}
}

/** Names are written in their own language, so everyone can find theirs. */
export const LOCALES = [
  { code: 'en', name: 'English', dir: 'ltr' },
  { code: 'fr', name: 'Français', dir: 'ltr' },
  { code: 'ar', name: 'العربية', dir: 'rtl' },
] as const

export type Locale = (typeof LOCALES)[number]['code']

const DEFAULT_LOCALE: Locale = 'en'
const STORAGE_KEY = 'app:locale'

export function isLocale(value: unknown): value is Locale {
  return LOCALES.some((locale) => locale.code === value)
}

function initialLocale(): Locale {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    if (isLocale(saved)) return saved
  } catch {
    // Storage unavailable (private mode, blocked): use the browser language.
  }

  for (const tag of navigator.languages ?? [navigator.language]) {
    const base = tag?.split('-')[0]?.toLowerCase()
    if (isLocale(base)) return base
  }
  return DEFAULT_LOCALE
}

/** Arabic has six plural forms: zero | one | two | few (3-10) | many (11-99) | other. */
const ARABIC_FORMS: Intl.LDMLPluralRule[] = ['zero', 'one', 'two', 'few', 'many', 'other']
const arabicPlurals = new Intl.PluralRules('ar')

export const i18n = createI18n({
  legacy: false,
  locale: initialLocale(),
  fallbackLocale: DEFAULT_LOCALE,
  messages: { en, fr, ar },
  pluralRules: {
    // "0 seconde, 1 seconde, 2 secondes"
    fr: (choice) => (Math.abs(choice) < 2 ? 0 : 1),
    ar: (choice, choicesLength) =>
      choicesLength === ARABIC_FORMS.length
        ? ARABIC_FORMS.indexOf(arabicPlurals.select(choice))
        : choice === 1
          ? 0
          : 1,
  },
})

/** Translate outside components. Inside components prefer `useI18n().t`. */
export const t = i18n.global.t

export function currentLocale(): Locale {
  const value = i18n.global.locale.value
  return isLocale(value) ? value : DEFAULT_LOCALE
}

/** <html lang dir>: screen readers, fonts, hyphenation and right-to-left layout follow it. */
function applyToDocument(locale: Locale): void {
  const dir = LOCALES.find((item) => item.code === locale)?.dir ?? 'ltr'
  document.documentElement.lang = locale
  document.documentElement.dir = dir
}

export function setLocale(locale: Locale): void {
  i18n.global.locale.value = locale
  applyToDocument(locale)
  try {
    localStorage.setItem(STORAGE_KEY, locale)
  } catch {
    // Not persisted: the choice still applies until the page is closed.
  }
}

applyToDocument(currentLocale())
