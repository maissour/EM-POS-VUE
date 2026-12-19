import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

/**
 * Number, money and date formatting in the current language, with Algerian conventions
 * (currency DZD: "96 300 DA" in French, "96.300 د.ج." in Arabic; 24-hour clock).
 * Re-formats automatically when the language changes.
 */
export function useFormat() {
  const { locale } = useI18n()
  const tag = computed(() => `${locale.value}-DZ`)

  const money = (value: number): string =>
    new Intl.NumberFormat(tag.value, {
      style: 'currency',
      currency: 'DZD',
      maximumFractionDigits: 0,
    }).format(value)

  const number = (value: number): string => new Intl.NumberFormat(tag.value).format(value)

  /** Short axis labels: 100K, 100 k, 100 ألف. */
  const compact = (value: number): string =>
    new Intl.NumberFormat(tag.value, { notation: 'compact', maximumFractionDigits: 1 }).format(
      value,
    )

  /** Signed change, e.g. +10.4% (0.104 in). */
  const change = (ratio: number): string =>
    new Intl.NumberFormat(tag.value, {
      style: 'percent',
      maximumFractionDigits: 1,
      signDisplay: 'exceptZero',
    }).format(ratio)

  /** Share or margin, e.g. 25.5% (0.255 in). */
  const percent = (ratio: number): string =>
    new Intl.NumberFormat(tag.value, { style: 'percent', maximumFractionDigits: 1 }).format(ratio)

  const weekday = (date: Date): string =>
    new Intl.DateTimeFormat(tag.value, { weekday: 'short' }).format(date)

  const longDate = (date: Date): string =>
    new Intl.DateTimeFormat(tag.value, { dateStyle: 'full' }).format(date)

  const shortDate = (date: Date): string =>
    new Intl.DateTimeFormat(tag.value, { day: 'numeric', month: 'short' }).format(date)

  const time = (date: Date): string =>
    new Intl.DateTimeFormat(tag.value, {
      hour: '2-digit',
      minute: '2-digit',
      hourCycle: 'h23',
    }).format(date)

  /** "3 days ago", "il y a 3 jours", "قبل 3 أيام". */
  const daysAgo = (date: Date): string => {
    // Whole calendar days: compare both dates at midnight, so the time of day does not matter.
    const startOfDay = (value: Date) => new Date(value).setHours(0, 0, 0, 0)
    const days = Math.round((startOfDay(date) - startOfDay(new Date())) / 86_400_000)
    return new Intl.RelativeTimeFormat(tag.value, { numeric: 'auto' }).format(days, 'day')
  }

  return { money, number, compact, change, percent, weekday, longDate, shortDate, time, daysAgo }
}
