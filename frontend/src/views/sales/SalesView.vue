<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import {
  faCashRegister,
  faCoins,
  faCreditCard,
  faHandHoldingDollar,
  faMagnifyingGlass,
  faMoneyBillWave,
  faReceipt,
  faRotateLeft,
  faRotateRight,
  faSpinner,
  faTriangleExclamation,
  faWallet,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import StatCard from '@/components/dashboard/StatCard.vue'
import BreakdownCard, { type BreakdownRow } from '@/components/sales/BreakdownCard.vue'
import SaleDetailsSheet from '@/components/sales/SaleDetailsSheet.vue'
import SalesGrid from '@/components/sales/SalesGrid.vue'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useFormat } from '@/composables/useFormat'
import type { SaleRecord, SaleStatus } from '@/data/sales.mock'
import { describeCommonError } from '@/lib/api/describeError'
import { useSalesStore } from '@/stores/sales'
import type { PaymentMethod } from '@/types/pos'

/** Sales: every ticket of the period, its figures, and the details of one sale (kept in the backend). */
const { t } = useI18n()
const { money, number } = useFormat()
const store = useSalesStore()

onMounted(() => store.load())

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('sales.list.loadFailedTitle')) ?? {
        title: t('sales.list.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const sales = computed(() => store.sales)

type Period = 'today' | 'week' | 'month'
const periods: { value: Period; days: number }[] = [
  { value: 'today', days: 1 },
  { value: 'week', days: 7 },
  { value: 'month', days: 30 },
]
const period = ref<Period>('today')

/** The period ends now; the previous one is the same span just before it (yesterday until this time...). */
function range(days: number, offset: number): [number, number] {
  const start = new Date()
  start.setHours(0, 0, 0, 0)
  start.setDate(start.getDate() - (days - 1) - offset * days)
  const end = new Date()
  end.setDate(end.getDate() - offset * days)
  return [start.getTime(), end.getTime()]
}

function salesBetween([start, end]: [number, number]): SaleRecord[] {
  return sales.value.filter((sale) => sale.date.getTime() >= start && sale.date.getTime() <= end)
}

const days = computed(() => periods.find((item) => item.value === period.value)!.days)
const periodSales = computed(() => salesBetween(range(days.value, 0)))
const previousSales = computed(() => salesBetween(range(days.value, 1)))

function summarize(list: SaleRecord[]) {
  const completed = list.filter((sale) => sale.status === 'completed')
  const revenue = completed.reduce((sum, sale) => sum + sale.total, 0)
  const refunded = list.filter((sale) => sale.status === 'refunded')
  return {
    revenue,
    count: completed.length,
    average: completed.length ? revenue / completed.length : 0,
    refundsAmount: refunded.reduce((sum, sale) => sum + sale.total, 0),
    refundsCount: refunded.length,
  }
}

const current = computed(() => summarize(periodSales.value))
const previous = computed(() => summarize(previousSales.value))
const comparison = computed(() => t(`sales.compare.${period.value}`))

const methodIcons = { cash: faMoneyBillWave, card: faCreditCard, credit: faHandHoldingDollar }

function breakdown(keyOf: (sale: SaleRecord) => string, labelOf: (key: string) => string) {
  const groups = new Map<string, BreakdownRow>()
  for (const sale of periodSales.value) {
    if (sale.status !== 'completed') continue
    const key = keyOf(sale)
    const row = groups.get(key) ?? { key, label: labelOf(key), amount: 0, count: 0 }
    row.amount += sale.total
    row.count += 1
    groups.set(key, row)
  }
  return [...groups.values()].sort((a, b) => b.amount - a.amount)
}

const methodRows = computed(() =>
  breakdown(
    (sale) => sale.method,
    (key) => t(`pos.payment.${key}`),
  ).map((row) => ({ ...row, icon: methodIcons[row.key as PaymentMethod] })),
)
const cashierRows = computed(() =>
  breakdown(
    (sale) => sale.cashier,
    (key) => key,
  ),
)

// Filters of the list.
const search = ref('')
const method = ref<PaymentMethod | 'all'>('all')
const status = ref<SaleStatus | 'all'>('all')

const filtersActive = computed(
  () => search.value.trim() !== '' || method.value !== 'all' || status.value !== 'all',
)

function resetFilters(): void {
  search.value = ''
  method.value = 'all'
  status.value = 'all'
}

const filteredSales = computed(() => {
  const query = search.value.trim().toLowerCase()
  return periodSales.value.filter(
    (sale) =>
      (method.value === 'all' || sale.method === method.value) &&
      (status.value === 'all' || sale.status === status.value) &&
      (!query ||
        sale.number.toLowerCase().includes(query) ||
        sale.cashier.toLowerCase().includes(query) ||
        (sale.client ?? t('sales.walkIn')).toLowerCase().includes(query)),
  )
})

const filteredTotal = computed(() =>
  filteredSales.value
    .filter((sale) => sale.status === 'completed')
    .reduce((sum, sale) => sum + sale.total, 0),
)

// The grid keeps its page and sort while it lives: a new list starts it again on page 1.
const gridKey = computed(() => [period.value, search.value, method.value, status.value].join('|'))

// Details panel.
const selectedId = ref<number | null>(null)
const detailsOpen = ref(false)
const selectedSale = computed(
  () => sales.value.find((sale) => sale.id === selectedId.value) ?? null,
)

function openSale(id: number): void {
  selectedId.value = id
  detailsOpen.value = true
}

const segmentClass =
  'flex h-8 cursor-pointer items-center rounded-md px-3 text-sm font-medium outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50'
</script>

<template>
  <main class="flex-1 bg-muted/30">
    <div class="space-y-6 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
      <!-- Title, period and new sale -->
      <header class="flex flex-wrap items-end justify-between gap-4">
        <div class="space-y-1">
          <h1 class="text-2xl font-semibold tracking-tight">{{ t('sales.title') }}</h1>
          <p class="text-sm text-muted-foreground">{{ t('sales.description') }}</p>
        </div>

        <div class="flex flex-wrap items-center gap-3">
          <div
            role="radiogroup"
            :aria-label="t('sales.period.label')"
            class="flex rounded-lg bg-card p-1 ring-1 ring-foreground/10"
          >
            <button
              v-for="item in periods"
              :key="item.value"
              type="button"
              role="radio"
              :aria-checked="period === item.value"
              :class="[
                segmentClass,
                period === item.value
                  ? 'bg-primary text-primary-foreground'
                  : 'text-muted-foreground hover:bg-muted hover:text-foreground',
              ]"
              @click="period = item.value"
            >
              {{ t(`sales.period.${item.value}`) }}
            </button>
          </div>

          <RouterLink
            to="/service"
            class="flex h-10 items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
          >
            <FontAwesomeIcon :icon="faCashRegister" class="size-3.5" />
            {{ t('sales.newSale') }}
          </RouterLink>
        </div>
      </header>

      <!-- Key figures -->
      <section class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          :label="t('sales.stats.revenue')"
          :value="money(current.revenue)"
          :icon="faCoins"
          :current="current.revenue"
          :previous="previous.revenue"
          :comparison="comparison"
        />
        <StatCard
          :label="t('sales.stats.count')"
          :value="number(current.count)"
          :icon="faReceipt"
          :current="current.count"
          :previous="previous.count"
          :comparison="comparison"
        />
        <StatCard
          :label="t('sales.stats.average')"
          :value="money(current.average)"
          :icon="faWallet"
          :current="current.average"
          :previous="previous.average"
          :comparison="comparison"
        />
        <StatCard
          :label="t('sales.stats.refunds')"
          :value="money(current.refundsAmount)"
          :icon="faRotateLeft"
          :note="t('sales.stats.refundsCount', current.refundsCount)"
        />
      </section>

      <!-- Revenue split -->
      <section class="grid gap-4 lg:grid-cols-2">
        <BreakdownCard
          :title="t('sales.methods.title')"
          :description="t('sales.methods.description')"
          :rows="methodRows"
        />
        <BreakdownCard
          :title="t('sales.cashiers.title')"
          :description="t('sales.cashiers.description')"
          :rows="cashierRows"
        />
      </section>

      <!-- List -->
      <Card>
        <CardHeader>
          <CardTitle>{{ t('sales.list.title') }}</CardTitle>
          <CardDescription>{{ t('sales.list.description') }}</CardDescription>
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
                :aria-label="t('sales.list.searchLabel')"
                :placeholder="t('sales.list.search')"
                class="h-9 w-full rounded-lg border bg-background ps-9 pe-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
              />
            </div>

            <Select v-model="method">
              <SelectTrigger
                class="h-9 w-40 cursor-pointer"
                :aria-label="t('sales.columns.method')"
              >
                <SelectValue>{{
                  method === 'all' ? t('sales.list.allMethods') : t(`pos.payment.${method}`)
                }}</SelectValue>
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="all">{{ t('sales.list.allMethods') }}</SelectItem>
                <SelectItem v-for="key in ['cash', 'card', 'credit']" :key="key" :value="key">
                  {{ t(`pos.payment.${key}`) }}
                </SelectItem>
              </SelectContent>
            </Select>

            <Select v-model="status">
              <SelectTrigger
                class="h-9 w-40 cursor-pointer"
                :aria-label="t('sales.columns.status')"
              >
                <SelectValue>{{
                  status === 'all' ? t('sales.list.allStatuses') : t(`sales.status.${status}`)
                }}</SelectValue>
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="all">{{ t('sales.list.allStatuses') }}</SelectItem>
                <SelectItem v-for="key in ['completed', 'refunded']" :key="key" :value="key">
                  {{ t(`sales.status.${key}`) }}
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
              {{ t('sales.list.reset') }}
            </button>

            <p class="ms-auto text-sm text-muted-foreground" role="status">
              {{ t('sales.list.count', filteredSales.length) }} ·
              <span class="font-medium text-foreground tabular-nums">{{
                money(filteredTotal)
              }}</span>
            </p>
          </div>

          <p
            v-if="store.state === 'loading'"
            role="status"
            class="flex items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-sm text-muted-foreground"
          >
            <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
            {{ t('sales.list.loading') }}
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
              {{ t('sales.list.retry') }}
            </button>
          </div>
          <div
            v-else-if="!store.sales.length"
            class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
          >
            <span
              class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
              aria-hidden="true"
            >
              <FontAwesomeIcon :icon="faReceipt" class="size-5" />
            </span>
            <p class="font-medium">{{ t('sales.list.firstTitle') }}</p>
            <p class="max-w-sm text-sm text-muted-foreground">{{ t('sales.list.firstText') }}</p>
            <RouterLink
              to="/service"
              class="mt-1 flex h-9 items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
            >
              <FontAwesomeIcon :icon="faCashRegister" class="size-3.5" />
              {{ t('sales.newSale') }}
            </RouterLink>
          </div>
          <SalesGrid
            v-else-if="filteredSales.length"
            :key="gridKey"
            :sales="filteredSales"
            :selected-id="selectedId"
            @open="openSale"
          />
          <div
            v-else
            class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
          >
            <span
              class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
              aria-hidden="true"
            >
              <FontAwesomeIcon :icon="faReceipt" class="size-5" />
            </span>
            <p class="font-medium">{{ t('sales.list.emptyTitle') }}</p>
            <p class="max-w-xs text-sm text-muted-foreground">{{ t('sales.list.emptyText') }}</p>
          </div>
        </CardContent>
      </Card>
    </div>

    <SaleDetailsSheet v-model:open="detailsOpen" :sale="selectedSale" />
  </main>
</template>
