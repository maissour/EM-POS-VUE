<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import {
  faBoxesStacked,
  faCartPlus,
  faFileInvoiceDollar,
  faMagnifyingGlass,
  faRotateRight,
  faSpinner,
  faTruckFast,
  faTruckRampBox,
  faTriangleExclamation,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import StatCard from '@/components/dashboard/StatCard.vue'
import ExpectedDeliveriesCard from '@/components/purchases/ExpectedDeliveriesCard.vue'
import PurchaseDetailsSheet from '@/components/purchases/PurchaseDetailsSheet.vue'
import PurchasesGrid from '@/components/purchases/PurchasesGrid.vue'
import SupplierBalancesCard, {
  type SupplierBalance,
} from '@/components/purchases/SupplierBalancesCard.vue'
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
import {
  paymentStatus,
  type PaymentStatus,
  type Purchase,
  type PurchaseStatus,
} from '@/data/purchases.mock'
import { usePurchasesStore } from '@/stores/purchases'
import { useSuppliersStore } from '@/stores/suppliers'

/**
 * Purchases: stock bought from suppliers. Orders to receive, what is owed to each supplier,
 * and every purchase with its details (kept in the backend, see stores/purchases.ts).
 */
const { t } = useI18n()
const { money, number } = useFormat()
const store = usePurchasesStore()
const suppliersStore = useSuppliersStore()
const route = useRoute()
const router = useRouter()

// The details panel shows the supplier's phone and payment term.
onMounted(() => Promise.all([store.load(), suppliersStore.load()]))

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('purchases.list.loadFailedTitle')) ?? {
        title: t('purchases.list.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const DAY = 86_400_000
const startOfToday = new Date().setHours(0, 0, 0, 0)
const last30Days = startOfToday - 29 * DAY

const balanceOf = (purchase: Purchase) =>
  purchase.status === 'cancelled' ? 0 : purchase.total - purchase.paid

// Key figures.
const received30 = computed(() =>
  store.purchases.filter(
    (purchase) =>
      purchase.status === 'received' && (purchase.receivedAt?.getTime() ?? 0) >= last30Days,
  ),
)
const receivedTotal = computed(() => received30.value.reduce((sum, item) => sum + item.total, 0))
const unitsReceived = computed(() => received30.value.reduce((sum, item) => sum + item.items, 0))
const productsReceived = computed(
  () => new Set(received30.value.flatMap((item) => item.lines.map((line) => line.productId))).size,
)

const orders = computed(() =>
  store.purchases
    .filter((purchase) => purchase.status === 'ordered')
    .sort((a, b) => (a.expectedAt?.getTime() ?? 0) - (b.expectedAt?.getTime() ?? 0)),
)
const ordersTotal = computed(() => orders.value.reduce((sum, item) => sum + item.total, 0))
const lateOrders = computed(
  () => orders.value.filter((item) => (item.expectedAt?.getTime() ?? 0) < startOfToday).length,
)

const isOverdue = (purchase: Purchase) =>
  balanceOf(purchase) > 0 && !!purchase.dueDate && purchase.dueDate.getTime() < startOfToday

const owed = computed(() =>
  store.purchases
    .filter((purchase) => purchase.status === 'received')
    .reduce((sum, purchase) => sum + balanceOf(purchase), 0),
)
const overdueCount = computed(() => store.purchases.filter(isOverdue).length)

const balances = computed<SupplierBalance[]>(() => {
  const rows = new Map<number, SupplierBalance>()
  for (const purchase of store.purchases) {
    const balance = balanceOf(purchase)
    if (purchase.status !== 'received' || balance <= 0) continue
    const row = rows.get(purchase.supplierId) ?? {
      supplierId: purchase.supplierId,
      name: purchase.supplierName,
      balance: 0,
      overdue: 0,
      nextDue: null,
    }
    row.balance += balance
    if (isOverdue(purchase)) row.overdue += balance
    else if (purchase.dueDate && (!row.nextDue || purchase.dueDate < row.nextDue))
      row.nextDue = purchase.dueDate
    rows.set(purchase.supplierId, row)
  }
  return [...rows.values()].sort((a, b) => b.balance - a.balance)
})

// Filters of the list.
const search = ref('')
const status = ref<PurchaseStatus | 'all'>('all')
const payment = ref<PaymentStatus | 'all'>('all')

const filtersActive = computed(
  () => search.value.trim() !== '' || status.value !== 'all' || payment.value !== 'all',
)

function resetFilters(): void {
  search.value = ''
  status.value = 'all'
  payment.value = 'all'
}

const filtered = computed(() => {
  const query = search.value.trim().toLowerCase()
  return store.purchases.filter(
    (purchase) =>
      (status.value === 'all' || purchase.status === status.value) &&
      (payment.value === 'all' ||
        (purchase.status !== 'cancelled' && paymentStatus(purchase) === payment.value)) &&
      (!query ||
        purchase.number.toLowerCase().includes(query) ||
        purchase.supplierName.toLowerCase().includes(query) ||
        (purchase.reference ?? '').toLowerCase().includes(query)),
  )
})

const filteredTotal = computed(() =>
  filtered.value
    .filter((purchase) => purchase.status !== 'cancelled')
    .reduce((sum, purchase) => sum + purchase.total, 0),
)

// The grid keeps its page and sort while it lives: a new list starts it again on page 1.
const gridKey = computed(() => [search.value, status.value, payment.value].join('|'))

const listSection = ref<HTMLElement | null>(null)

/** From the supplier balances card: list that supplier's unpaid purchases. */
function showSupplier(name: string): void {
  search.value = name
  status.value = 'all'
  payment.value = 'all'
  listSection.value?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

// Details panel.
const selectedId = ref<number | null>(null)
const detailsOpen = ref(false)
const selected = computed(() =>
  selectedId.value === null ? null : (store.find(selectedId.value) ?? null),
)

function openPurchase(id: number): void {
  selectedId.value = id
  detailsOpen.value = true
}

// After saving a new purchase, the New purchase screen comes back here with ?open=<id>.
watch(
  [() => route.query.open, () => store.state],
  ([value]) => {
    const id = Number(value)
    if (!value || !store.find(id)) return
    openPurchase(id)
    router.replace({ query: {} })
  },
  { immediate: true },
)

// From the Supplier page: ?supplier=<name> lists that supplier's purchases.
watch(
  () => route.query.supplier,
  (value) => {
    if (typeof value !== 'string' || !value) return
    search.value = value
    status.value = 'all'
    payment.value = 'all'
    router.replace({ query: {} })
  },
  { immediate: true },
)

const statusOptions: PurchaseStatus[] = ['ordered', 'received', 'cancelled']
const paymentOptions: PaymentStatus[] = ['unpaid', 'partial', 'paid']
</script>

<template>
  <main class="flex-1 bg-muted/30">
    <div class="space-y-6 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
      <!-- Title and new purchase -->
      <header class="flex flex-wrap items-end justify-between gap-4">
        <div class="space-y-1">
          <h1 class="text-2xl font-semibold tracking-tight">{{ t('purchases.title') }}</h1>
          <p class="text-sm text-muted-foreground">{{ t('purchases.description') }}</p>
        </div>

        <RouterLink
          :to="{ name: 'purchase-new' }"
          class="flex h-10 items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          <FontAwesomeIcon :icon="faCartPlus" class="size-3.5" />
          {{ t('purchases.newPurchase') }}
        </RouterLink>
      </header>

      <!-- Key figures -->
      <section class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          :label="t('purchases.stats.received')"
          :value="money(receivedTotal)"
          :icon="faTruckRampBox"
          :note="t('purchases.stats.deliveries', received30.length)"
        />
        <StatCard
          :label="t('purchases.stats.toReceive')"
          :value="money(ordersTotal)"
          :icon="faTruckFast"
          :note="
            lateOrders
              ? t('purchases.stats.ordersLate', {
                  orders: t('purchases.stats.orders', orders.length),
                  late: lateOrders,
                })
              : t('purchases.stats.orders', orders.length)
          "
        />
        <StatCard
          :label="t('purchases.stats.owed')"
          :value="money(owed)"
          :icon="faFileInvoiceDollar"
          :note="t('purchases.stats.overdue', overdueCount)"
        />
        <StatCard
          :label="t('purchases.stats.units')"
          :value="number(unitsReceived)"
          :icon="faBoxesStacked"
          :note="t('purchases.stats.products', productsReceived)"
        />
      </section>

      <!-- What to follow up -->
      <section class="grid gap-4 lg:grid-cols-2">
        <ExpectedDeliveriesCard :orders="orders" @open="openPurchase" />
        <SupplierBalancesCard :balances="balances" @select="showSupplier" />
      </section>

      <!-- List -->
      <section ref="listSection" class="scroll-mt-4">
        <Card>
          <CardHeader>
            <CardTitle>{{ t('purchases.list.title') }}</CardTitle>
            <CardDescription>{{ t('purchases.list.description') }}</CardDescription>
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
                  :aria-label="t('purchases.list.searchLabel')"
                  :placeholder="t('purchases.list.search')"
                  class="h-9 w-full rounded-lg border bg-background ps-9 pe-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
                />
              </div>

              <Select v-model="status">
                <SelectTrigger
                  class="h-9 w-44 cursor-pointer"
                  :aria-label="t('purchases.columns.status')"
                >
                  <SelectValue>{{
                    status === 'all'
                      ? t('purchases.list.allStatuses')
                      : t(`purchases.status.${status}`)
                  }}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">{{ t('purchases.list.allStatuses') }}</SelectItem>
                  <SelectItem v-for="key in statusOptions" :key="key" :value="key">
                    {{ t(`purchases.status.${key}`) }}
                  </SelectItem>
                </SelectContent>
              </Select>

              <Select v-model="payment">
                <SelectTrigger
                  class="h-9 w-44 cursor-pointer"
                  :aria-label="t('purchases.columns.payment')"
                >
                  <SelectValue>{{
                    payment === 'all'
                      ? t('purchases.list.allPayments')
                      : t(`purchases.payment.${payment}`)
                  }}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">{{ t('purchases.list.allPayments') }}</SelectItem>
                  <SelectItem v-for="key in paymentOptions" :key="key" :value="key">
                    {{ t(`purchases.payment.${key}`) }}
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
                {{ t('purchases.list.reset') }}
              </button>

              <p class="ms-auto text-sm text-muted-foreground" role="status">
                {{ t('purchases.list.count', filtered.length) }} ·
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
              {{ t('purchases.list.loading') }}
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
                {{ t('purchases.list.retry') }}
              </button>
            </div>
            <div
              v-else-if="!store.purchases.length"
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faTruckRampBox" class="size-5" />
              </span>
              <p class="font-medium">{{ t('purchases.list.firstTitle') }}</p>
              <p class="max-w-sm text-sm text-muted-foreground">
                {{ t('purchases.list.firstText') }}
              </p>
              <RouterLink
                :to="{ name: 'purchase-new' }"
                class="mt-1 flex h-9 items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
              >
                <FontAwesomeIcon :icon="faCartPlus" class="size-3.5" />
                {{ t('purchases.newPurchase') }}
              </RouterLink>
            </div>
            <PurchasesGrid
              v-else-if="filtered.length"
              :key="gridKey"
              :purchases="filtered"
              :selected-id="selectedId"
              @open="openPurchase"
            />
            <div
              v-else
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faTruckRampBox" class="size-5" />
              </span>
              <p class="font-medium">{{ t('purchases.list.emptyTitle') }}</p>
              <p class="max-w-xs text-sm text-muted-foreground">
                {{ t('purchases.list.emptyText') }}
              </p>
            </div>
          </CardContent>
        </Card>
      </section>
    </div>

    <PurchaseDetailsSheet v-model:open="detailsOpen" :purchase="selected" />
  </main>
</template>
