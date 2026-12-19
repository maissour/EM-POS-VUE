import { ref } from 'vue'
import { defineStore } from 'pinia'

import { homeService } from '@/services/home.service'
import type { DaySales, HomeDto } from '@/types/home'

export interface HomeData extends Omit<HomeDto, 'week'> {
  week: DaySales[]
}

/** "2026-12-08" as that day at midnight, local time (not UTC). */
function localDay(value: string): Date {
  const [year, month, day] = value.split('-').map(Number)
  return new Date(year!, month! - 1, day!)
}

function fromDto(dto: HomeDto): HomeData {
  return {
    ...dto,
    week: dto.week.map((day) => ({
      date: localDay(day.date),
      total: day.total,
      tickets: day.tickets,
    })),
  }
}

/**
 * The Home dashboard, computed by the backend (/api/home) from the recorded sales, products and
 * client accounts. Loaded again at each visit; what was shown stays while it reloads.
 */
export const useHomeStore = defineStore('home', () => {
  const data = ref<HomeData | null>(null)
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the dashboard once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    pending = homeService
      .get()
      .then((dto) => {
        data.value = fromDto(dto)
        state.value = 'ready'
        loadError.value = null
      })
      .catch((error: unknown) => {
        loadError.value = error
        if (state.value !== 'ready') state.value = 'error'
      })
      .finally(() => {
        pending = null
      })
    return pending
  }

  return { data, state, loadError, load }
})
