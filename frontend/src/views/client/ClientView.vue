<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faCircleExclamation,
  faClock,
  faHandHoldingDollar,
  faMagnifyingGlass,
  faRotateRight,
  faSpinner,
  faTriangleExclamation,
  faUserPlus,
  faUsers,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import ClientSheet from '@/components/clients/ClientSheet.vue'
import ClientsGrid, { type ClientRow } from '@/components/clients/ClientsGrid.vue'
import ToCollectCard, { type CollectRow } from '@/components/clients/ToCollectCard.vue'
import StatCard from '@/components/dashboard/StatCard.vue'
import BreakdownCard, { type BreakdownRow } from '@/components/sales/BreakdownCard.vue'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useFormat } from '@/composables/useFormat'
import { describeCommonError } from '@/lib/api/describeError'
import { useClientsStore, type ClientRecord, type CreditStatus } from '@/stores/clients'
import { useSalesStore } from '@/stores/sales'

/**
 * Clients: who buys, who owes. Credit accounts to collect, best clients, and every client with
 * their details, account and purchases (shared store: stores/clients.ts). Clients, their accounts
 * and their sales (the last 90 days) come from the backend.
 */
const { t } = useI18n()
const { money, number } = useFormat()
const store = useClientsStore()
const salesStore = useSalesStore()

onMounted(() => Promise.all([store.load(), salesStore.load()]))

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('clients.list.loadFailedTitle')) ?? {
        title: t('clients.list.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const since30 = Date.now() - 30 * 86_400_000

// Buying habits from the sales of the last 90 days (completed sales).
const habits = computed(() => {
  const result = new Map<number, { visits: number; spent: number; lastVisit: number }>()
  for (const sale of salesStore.sales) {
    if (sale.clientId === null || sale.status !== 'completed') continue
    const row = result.get(sale.clientId) ?? { visits: 0, spent: 0, lastVisit: 0 }
    if (sale.date.getTime() >= since30) {
      row.visits += 1
      row.spent += sale.total
    }
    row.lastVisit = Math.max(row.lastVisit, sale.date.getTime())
    result.set(sale.clientId, row)
  }
  return result
})

const revenue30 = computed(() =>
  salesStore.sales
    .filter((sale) => sale.status === 'completed' && sale.date.getTime() >= since30)
    .reduce((sum, sale) => sum + sale.total, 0),
)

const rows = computed<ClientRow[]>(() =>
  store.clients.map((client) => {
    const account = store.accountOf(client.id)
    const habit = habits.value.get(client.id)
    return {
      id: client.id,
      name: client.name,
      phone: client.phone,
      visits: habit?.visits ?? 0,
      spent: habit?.spent ?? 0,
      // A credit sale made at the till since the page loaded is a visit too.
      lastVisit: Math.max(
        habit?.lastVisit ?? 0,
        store
          .entriesOf(client.id)
          .find((entry) => entry.kind === 'sale')
          ?.date.getTime() ?? 0,
      ),
      balance: account.balance,
      creditLimit: client.creditLimit,
      status: account.status,
    }
  }),
)

// Key figures.
const activeCount = computed(() => rows.value.filter((row) => row.visits > 0).length)
const owing = computed(() => rows.value.filter((row) => row.balance > 0))
const owed = computed(() => owing.value.reduce((sum, row) => sum + row.balance, 0))
// Overdue within the limit (over-limit clients have their own figure, as in the list filters).
const late = computed(() => rows.value.filter((row) => row.status === 'overdue'))
const lateAmount = computed(() => late.value.reduce((sum, row) => sum + row.balance, 0))
const overLimitCount = computed(() => rows.value.filter((row) => row.status === 'overLimit').length)

const toCollect = computed<CollectRow[]>(() =>
  store.clients
    .map((client) => ({ client, account: store.accountOf(client.id) }))
    .filter((row) => row.account.balance > 0)
    .sort((a, b) => b.account.balance - a.account.balance)
    .slice(0, 6),
)

const bestClients = computed<BreakdownRow[]>(() =>
  rows.value
    .filter((row) => row.spent > 0)
    .sort((a, b) => b.spent - a.spent)
    .slice(0, 5)
    .map((row) => ({ key: String(row.id), label: row.name, amount: row.spent, count: row.visits })),
)

// Filters.
const search = ref('')
const status = ref<CreditStatus | 'all'>('all')
const statusOptions: CreditStatus[] = ['clear', 'owes', 'overdue', 'overLimit']

const filtersActive = computed(() => search.value.trim() !== '' || status.value !== 'all')

function resetFilters(): void {
  search.value = ''
  status.value = 'all'
}

const filtered = computed(() => {
  const query = search.value.trim().toLowerCase()
  const digits = query.replace(/\D/g, '')
  return rows.value
    .filter(
      (row) =>
        (status.value === 'all' || row.status === status.value) &&
        (!query ||
          row.name.toLowerCase().includes(query) ||
          (digits.length >= 2 && row.phone.replace(/\D/g, '').includes(digits))),
    )
    .sort((a, b) => b.balance - a.balance || a.name.localeCompare(b.name))
})

// The grid keeps its page and sort while it lives: a new list starts it again on page 1.
const gridKey = computed(() => [search.value, status.value, store.clients.length].join('|'))

const listSection = ref<HTMLElement | null>(null)

function showStatus(value: CreditStatus): void {
  resetFilters()
  status.value = value
  listSection.value?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

// Client panel: an existing client, or a new one (selectedId null).
const selectedId = ref<number | null>(null)
const sheetOpen = ref(false)
const selected = computed(() =>
  selectedId.value === null ? null : (store.find(selectedId.value) ?? null),
)

function openClient(id: number): void {
  selectedId.value = id
  sheetOpen.value = true
}

function newClient(): void {
  selectedId.value = null
  sheetOpen.value = true
}

const notice = ref<{ text: string; key: number } | null>(null)

function onSaved(client: ClientRecord, created: boolean): void {
  selectedId.value = client.id
  notice.value = {
    text: t(created ? 'clients.notice.created' : 'clients.notice.updated', { name: client.name }),
    key: Date.now(),
  }
  sheetOpen.value = false
}
</script>

<template>
  <main class="flex-1 bg-muted/30">
    <div class="space-y-6 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
      <!-- Title and new client -->
      <header class="flex flex-wrap items-end justify-between gap-4">
        <div class="space-y-1">
          <h1 class="text-2xl font-semibold tracking-tight">{{ t('clients.title') }}</h1>
          <p class="text-sm text-muted-foreground">{{ t('clients.description') }}</p>
        </div>
        <button
          type="button"
          class="flex h-10 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="newClient"
        >
          <FontAwesomeIcon :icon="faUserPlus" class="size-3.5" />
          {{ t('clients.newClient') }}
        </button>
      </header>

      <p
        v-if="notice"
        :key="notice.key"
        role="status"
        class="flex items-center gap-2 rounded-lg bg-emerald-50 px-3 py-2 text-sm font-medium text-emerald-700 duration-300 animate-in fade-in slide-in-from-top-1"
      >
        <FontAwesomeIcon :icon="faUsers" class="size-3.5" />
        <span class="flex-1">{{ notice.text }}</span>
        <button
          type="button"
          class="flex size-6 cursor-pointer items-center justify-center rounded-md outline-none hover:bg-black/5 focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('clients.form.close')"
          @click="notice = null"
        >
          <FontAwesomeIcon :icon="faXmark" class="size-3" />
        </button>
      </p>

      <!-- Key figures -->
      <section class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          :label="t('clients.stats.clients')"
          :value="number(store.clients.length)"
          :icon="faUsers"
          :note="t('clients.stats.active', activeCount)"
        />
        <StatCard
          :label="t('clients.stats.owed')"
          :value="money(owed)"
          :icon="faHandHoldingDollar"
          :note="t('clients.stats.owing', owing.length)"
        />
        <button
          type="button"
          class="cursor-pointer rounded-xl text-start outline-none transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="showStatus('overdue')"
        >
          <StatCard
            :label="t('clients.stats.late')"
            :value="money(lateAmount)"
            :icon="faClock"
            :note="t('clients.stats.lateClients', late.length)"
          />
        </button>
        <button
          type="button"
          class="cursor-pointer rounded-xl text-start outline-none transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="showStatus('overLimit')"
        >
          <StatCard
            :label="t('clients.stats.overLimit')"
            :value="number(overLimitCount)"
            :icon="faCircleExclamation"
            :note="t('clients.stats.showList')"
          />
        </button>
      </section>

      <!-- Follow-up -->
      <section class="grid gap-4 lg:grid-cols-2">
        <ToCollectCard :rows="toCollect" @open="openClient" />
        <BreakdownCard
          :title="t('clients.best.title')"
          :description="t('clients.best.description')"
          :rows="bestClients"
          :total="revenue30"
        />
      </section>

      <!-- List -->
      <section ref="listSection" class="scroll-mt-4">
        <Card>
          <CardHeader>
            <CardTitle>{{ t('clients.list.title') }}</CardTitle>
            <CardDescription>{{ t('clients.list.description') }}</CardDescription>
          </CardHeader>
          <CardContent class="space-y-4">
            <div class="flex flex-wrap items-center gap-3">
              <div class="relative min-w-60 flex-1 sm:max-w-sm">
                <FontAwesomeIcon
                  :icon="faMagnifyingGlass"
                  class="pointer-events-none absolute start-3 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
                />
                <input
                  v-model="search"
                  type="search"
                  :aria-label="t('clients.list.searchLabel')"
                  :placeholder="t('clients.list.search')"
                  class="h-9 w-full rounded-lg border bg-background ps-9 pe-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
                />
              </div>

              <Select v-model="status">
                <SelectTrigger
                  class="h-9 w-48 cursor-pointer"
                  :aria-label="t('clients.columns.status')"
                >
                  <SelectValue>{{
                    status === 'all' ? t('clients.list.allStatuses') : t(`clients.status.${status}`)
                  }}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">{{ t('clients.list.allStatuses') }}</SelectItem>
                  <SelectItem v-for="key in statusOptions" :key="key" :value="key">
                    {{ t(`clients.status.${key}`) }}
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
                {{ t('clients.list.reset') }}
              </button>

              <p class="ms-auto text-sm text-muted-foreground" aria-live="polite">
                {{ t('clients.list.count', filtered.length) }}
              </p>
            </div>

            <p
              v-if="store.state === 'loading'"
              role="status"
              class="flex items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-sm text-muted-foreground"
            >
              <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
              {{ t('clients.list.loading') }}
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
                {{ t('clients.list.retry') }}
              </button>
            </div>
            <div
              v-else-if="!store.clients.length"
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faUsers" class="size-5" />
              </span>
              <p class="font-medium">{{ t('clients.list.firstTitle') }}</p>
              <p class="max-w-sm text-sm text-muted-foreground">
                {{ t('clients.list.firstText') }}
              </p>
              <button
                type="button"
                class="mt-1 flex h-9 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
                @click="newClient"
              >
                <FontAwesomeIcon :icon="faUserPlus" class="size-3.5" />
                {{ t('clients.list.firstAction') }}
              </button>
            </div>
            <ClientsGrid
              v-else-if="filtered.length"
              :key="gridKey"
              :rows="filtered"
              :selected-id="selectedId"
              @open="openClient"
            />
            <div
              v-else
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faUsers" class="size-5" />
              </span>
              <p class="font-medium">{{ t('clients.list.emptyTitle') }}</p>
              <p class="max-w-xs text-sm text-muted-foreground">
                {{ t('clients.list.emptyText') }}
              </p>
            </div>
          </CardContent>
        </Card>
      </section>
    </div>

    <ClientSheet v-model:open="sheetOpen" :client="selected" @saved="onSaved" />
  </main>
</template>
