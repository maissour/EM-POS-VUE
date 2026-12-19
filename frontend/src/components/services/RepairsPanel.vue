<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faChevronRight,
  faMagnifyingGlass,
  faPlus,
  faRotateRight,
  faScrewdriverWrench,
  faSpinner,
  faTriangleExclamation,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import ServiceStatusBadge from '@/components/services/ServiceStatusBadge.vue'
import ServiceTicketSheet from '@/components/services/ServiceTicketSheet.vue'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useFormat } from '@/composables/useFormat'
import { describeCommonError } from '@/lib/api/describeError'
import { isOpen, useServicesStore } from '@/stores/services'
import type { ServiceStatus, ServiceTicket } from '@/types/service'

/**
 * Repairs tab of the Service page: devices customers left at the store, from drop-off to pickup
 * (stores/services.ts). Open repairs first; each one opens in a side panel.
 */
const { t } = useI18n()
const { money, shortDate } = useFormat()
const store = useServicesStore()

onMounted(() => store.load(true))

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('repairs.list.loadFailedTitle')) ?? {
        title: t('repairs.list.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const counts = computed(() => {
  const result = { waiting: 0, inProgress: 0, ready: 0 }
  for (const ticket of store.tickets) {
    if (ticket.status in result) result[ticket.status as keyof typeof result] += 1
  }
  return result
})

// Filters: open repairs by default.
type Filter = 'open' | ServiceStatus | 'all'
const filter = ref<Filter>('open')
const filters: Filter[] = [
  'open',
  'waiting',
  'inProgress',
  'ready',
  'delivered',
  'cancelled',
  'all',
]
const search = ref('')
const filtersActive = computed(() => search.value.trim() !== '' || filter.value !== 'open')

function resetFilters(): void {
  search.value = ''
  filter.value = 'open'
}

function showStatus(status: Filter): void {
  search.value = ''
  filter.value = status
}

// Ready for pickup first, then in progress, then waiting; the oldest first in each. Closed ones: newest first.
const order: Record<ServiceStatus, number> = {
  ready: 0,
  inProgress: 1,
  waiting: 2,
  delivered: 3,
  cancelled: 3,
}

const filtered = computed(() => {
  const query = search.value.trim().toLowerCase()
  const digits = query.replace(/\D/g, '')
  return store.tickets
    .filter((ticket) => {
      if (filter.value === 'open' && !isOpen(ticket)) return false
      if (filter.value !== 'open' && filter.value !== 'all' && ticket.status !== filter.value)
        return false
      if (!query) return true
      return (
        ticket.customerName.toLowerCase().includes(query) ||
        ticket.device.toLowerCase().includes(query) ||
        ticket.number.toLowerCase().includes(query) ||
        (digits.length >= 2 && ticket.customerPhone.replace(/\D/g, '').includes(digits))
      )
    })
    .sort((a, b) =>
      order[a.status] !== order[b.status]
        ? order[a.status] - order[b.status]
        : isOpen(a)
          ? a.id - b.id
          : b.id - a.id,
    )
})

// Side panel: an existing repair, or a new one (selectedId null).
const selectedId = ref<number | null>(null)
const sheetOpen = ref(false)
const selected = computed(() =>
  selectedId.value === null ? null : (store.find(selectedId.value) ?? null),
)

function openTicket(id: number): void {
  selectedId.value = id
  sheetOpen.value = true
}

function newTicket(): void {
  selectedId.value = null
  sheetOpen.value = true
}

const notice = ref<{ text: string; key: number } | null>(null)

function onSaved(ticket: ServiceTicket, created: boolean): void {
  selectedId.value = ticket.id
  notice.value = {
    text: t(created ? 'repairs.notice.created' : 'repairs.notice.updated', {
      number: ticket.number,
    }),
    key: Date.now(),
  }
  sheetOpen.value = false
}

defineExpose({ newTicket })
</script>

<template>
  <section class="space-y-5">
    <header class="flex flex-wrap items-end justify-between gap-4">
      <div class="space-y-1">
        <h2 class="text-xl font-semibold tracking-tight">{{ t('repairs.title') }}</h2>
        <p class="text-sm text-muted-foreground">{{ t('repairs.description') }}</p>
      </div>
      <button
        type="button"
        class="flex h-10 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
        @click="newTicket"
      >
        <FontAwesomeIcon :icon="faPlus" class="size-3.5" />
        {{ t('repairs.newRepair') }}
      </button>
    </header>

    <p
      v-if="notice"
      :key="notice.key"
      role="status"
      class="flex items-center gap-2 rounded-lg bg-emerald-50 px-3 py-2 text-sm font-medium text-emerald-700 duration-300 animate-in fade-in slide-in-from-top-1"
    >
      <FontAwesomeIcon :icon="faScrewdriverWrench" class="size-3.5" />
      <span class="flex-1">{{ notice.text }}</span>
      <button
        type="button"
        class="flex size-6 cursor-pointer items-center justify-center rounded-md outline-none hover:bg-black/5 focus-visible:ring-3 focus-visible:ring-ring/50"
        :aria-label="t('repairs.details.close')"
        @click="notice = null"
      >
        <FontAwesomeIcon :icon="faXmark" class="size-3" />
      </button>
    </p>

    <!-- Open repairs by status -->
    <div class="grid gap-3 sm:grid-cols-3">
      <button
        v-for="status in ['waiting', 'inProgress', 'ready'] as const"
        :key="status"
        type="button"
        class="flex cursor-pointer items-center justify-between gap-3 rounded-xl bg-card p-4 text-start ring-1 ring-foreground/10 outline-none transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50"
        :aria-pressed="filter === status"
        @click="showStatus(status)"
      >
        <ServiceStatusBadge :status="status" />
        <span class="text-2xl font-bold tabular-nums">{{ counts[status] }}</span>
      </button>
    </div>

    <div class="space-y-4 rounded-xl bg-card p-4 ring-1 ring-foreground/10 sm:p-5">
      <div class="flex flex-wrap items-center gap-3">
        <div class="relative min-w-60 flex-1 sm:max-w-sm">
          <FontAwesomeIcon
            :icon="faMagnifyingGlass"
            class="pointer-events-none absolute start-3 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
          />
          <input
            v-model="search"
            type="search"
            :aria-label="t('repairs.list.searchLabel')"
            :placeholder="t('repairs.list.search')"
            class="h-9 w-full rounded-lg border bg-background ps-9 pe-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
          />
        </div>

        <Select v-model="filter">
          <SelectTrigger
            class="h-9 w-48 cursor-pointer"
            :aria-label="t('repairs.list.statusLabel')"
          >
            <SelectValue>{{ t(`repairs.list.filter.${filter}`) }}</SelectValue>
          </SelectTrigger>
          <SelectContent>
            <SelectItem v-for="key in filters" :key="key" :value="key">
              {{ t(`repairs.list.filter.${key}`) }}
            </SelectItem>
          </SelectContent>
        </Select>

        <button
          v-if="filtersActive"
          type="button"
          class="flex h-9 cursor-pointer items-center gap-1.5 rounded-lg px-3 text-sm text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="resetFilters"
        >
          <FontAwesomeIcon :icon="faXmark" class="size-3" />
          {{ t('repairs.list.reset') }}
        </button>

        <p class="ms-auto text-sm text-muted-foreground" aria-live="polite">
          {{ t('repairs.list.count', filtered.length) }}
        </p>
      </div>

      <p
        v-if="store.state === 'loading'"
        role="status"
        class="flex items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-sm text-muted-foreground"
      >
        <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
        {{ t('repairs.list.loading') }}
      </p>
      <div
        v-else-if="loadError"
        role="alert"
        class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed border-destructive/40 p-10 text-center"
      >
        <span
          class="flex size-12 items-center justify-center rounded-2xl bg-destructive/10 text-destructive"
          aria-hidden="true"
        >
          <FontAwesomeIcon :icon="faTriangleExclamation" class="size-5" />
        </span>
        <p class="font-medium">{{ loadError.title }}</p>
        <p class="max-w-sm text-sm text-muted-foreground">{{ loadError.message }}</p>
        <button
          type="button"
          class="mt-1 flex h-9 cursor-pointer items-center gap-2 rounded-lg border bg-card px-4 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="store.load(true)"
        >
          <FontAwesomeIcon :icon="faRotateRight" class="size-3.5" />
          {{ t('repairs.list.retry') }}
        </button>
      </div>
      <div
        v-else-if="!store.tickets.length"
        class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
      >
        <span
          class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
          aria-hidden="true"
        >
          <FontAwesomeIcon :icon="faScrewdriverWrench" class="size-5" />
        </span>
        <p class="font-medium">{{ t('repairs.list.firstTitle') }}</p>
        <p class="max-w-sm text-sm text-muted-foreground">{{ t('repairs.list.firstText') }}</p>
        <button
          type="button"
          class="mt-1 flex h-9 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="newTicket"
        >
          <FontAwesomeIcon :icon="faPlus" class="size-3.5" />
          {{ t('repairs.newRepair') }}
        </button>
      </div>
      <ul v-else-if="filtered.length" class="divide-y rounded-xl border">
        <li v-for="ticket in filtered" :key="ticket.id">
          <button
            type="button"
            class="flex w-full cursor-pointer items-center gap-4 px-4 py-3 text-start outline-none transition-colors hover:bg-muted/60 focus-visible:bg-muted/60 focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:ring-inset"
            :class="selectedId === ticket.id && sheetOpen && 'bg-muted/60'"
            @click="openTicket(ticket.id)"
          >
            <div class="w-16 shrink-0 space-y-0.5">
              <p class="font-mono text-xs text-muted-foreground" dir="ltr">{{ ticket.number }}</p>
              <p class="text-xs text-muted-foreground">{{ shortDate(ticket.createdAt) }}</p>
            </div>
            <div class="min-w-0 flex-1 space-y-0.5">
              <p class="truncate text-sm font-medium">{{ ticket.device }}</p>
              <p class="truncate text-xs text-muted-foreground">
                {{ ticket.customerName }} · <span dir="ltr">{{ ticket.customerPhone }}</span> ·
                {{ ticket.problem }}
              </p>
            </div>
            <div class="hidden shrink-0 text-end sm:block">
              <p class="text-sm font-medium tabular-nums">
                {{ ticket.price > 0 ? money(ticket.price) : t('repairs.details.notQuoted') }}
              </p>
              <p v-if="ticket.due > 0" class="text-xs text-muted-foreground tabular-nums">
                {{ t('repairs.list.due', { amount: money(ticket.due) }) }}
              </p>
            </div>
            <ServiceStatusBadge :status="ticket.status" class="shrink-0" />
            <FontAwesomeIcon
              :icon="faChevronRight"
              class="size-3 shrink-0 text-muted-foreground rtl:rotate-180"
            />
          </button>
        </li>
      </ul>
      <div
        v-else
        class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
      >
        <span
          class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
          aria-hidden="true"
        >
          <FontAwesomeIcon :icon="faScrewdriverWrench" class="size-5" />
        </span>
        <p class="font-medium">{{ t('repairs.list.emptyTitle') }}</p>
        <p class="max-w-xs text-sm text-muted-foreground">{{ t('repairs.list.emptyText') }}</p>
      </div>
    </div>

    <ServiceTicketSheet v-model:open="sheetOpen" :ticket="selected" @saved="onSaved" />
  </section>
</template>
