<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import {
  faCalendarDay,
  faCartPlus,
  faClock,
  faFileInvoiceDollar,
  faMagnifyingGlass,
  faPlus,
  faRotateRight,
  faSpinner,
  faTriangleExclamation,
  faTruckField,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import StatCard from '@/components/dashboard/StatCard.vue'
import BreakdownCard, { type BreakdownRow } from '@/components/sales/BreakdownCard.vue'
import PaymentsDueCard from '@/components/suppliers/PaymentsDueCard.vue'
import ReorderCard, { type ReorderRow } from '@/components/suppliers/ReorderCard.vue'
import SupplierSheet from '@/components/suppliers/SupplierSheet.vue'
import SuppliersGrid, { type SupplierRow } from '@/components/suppliers/SuppliersGrid.vue'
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
import { stockLevel, useProductsStore } from '@/stores/products'
import { usePurchasesStore } from '@/stores/purchases'
import {
  DUE_SOON_DAYS,
  useSuppliersStore,
  type SupplierRecord,
  type SupplierStatus,
} from '@/stores/suppliers'

/**
 * Suppliers: who delivers what, what the shop owes them and when, and what to order again.
 * Shares its data with the purchase screens (stores/suppliers.ts, stores/purchases.ts) and the
 * stock of the catalog (stores/products.ts). Suppliers come from the backend (/api/suppliers);
 * purchases and stock are still in memory only.
 */
const { t } = useI18n()
const { money, number } = useFormat()
const store = useSuppliersStore()
const purchasesStore = usePurchasesStore()
const catalog = useProductsStore()

// What each supplier is owed comes from the purchases.
onMounted(() => Promise.all([store.load(), purchasesStore.load(), catalog.load()]))

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('suppliers.list.loadFailedTitle')) ?? {
        title: t('suppliers.list.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const DAY = 86_400_000
const since30 = Date.now() - 30 * DAY

// Products running low, by supplier (a supplier delivers the categories it is set up for).
const lowBySupplier = computed(() => {
  const result = new Map<number, { low: number; out: number }>()
  for (const supplier of store.suppliers) {
    const counts = { low: 0, out: 0 }
    for (const product of catalog.activeProducts) {
      if (!supplier.categories.includes(product.category)) continue
      const level = stockLevel(product)
      if (level !== 'ok') counts[level] += 1
    }
    result.set(supplier.id, counts)
  }
  return result
})

const rows = computed<SupplierRow[]>(() =>
  store.suppliers.map((supplier) => {
    const account = store.accountOf(supplier.id)
    const received = purchasesStore.purchases.filter(
      (purchase) => purchase.supplierId === supplier.id && purchase.status === 'received',
    )
    const low = lowBySupplier.value.get(supplier.id)!
    return {
      id: supplier.id,
      name: supplier.name,
      phone: supplier.phone,
      contact: supplier.contact,
      categories: supplier.categories,
      active: supplier.active,
      lastDelivery: Math.max(0, ...received.map((purchase) => purchase.receivedAt!.getTime())),
      bought: received
        .filter((purchase) => purchase.receivedAt!.getTime() >= since30)
        .reduce((sum, purchase) => sum + purchase.total, 0),
      lowStock: low.low + low.out,
      balance: account.balance,
      overdue: account.overdue,
      status: account.status,
    }
  }),
)

// Key figures.
const activeCount = computed(() => store.activeSuppliers.length)
const expectedThisWeek = computed(() => {
  const until = new Date().setHours(0, 0, 0, 0) + 7 * DAY
  return purchasesStore.purchases.filter(
    (purchase) =>
      purchase.status === 'ordered' && purchase.expectedAt && purchase.expectedAt.getTime() < until,
  ).length
})
const invoices = computed(() => store.suppliers.flatMap((s) => store.accountOf(s.id).invoices))
const owed = computed(() => rows.value.reduce((sum, row) => sum + row.balance, 0))
const owedTo = computed(() => rows.value.filter((row) => row.balance > 0).length)
const lateInvoices = computed(() => invoices.value.filter((invoice) => invoice.overdue))
const lateAmount = computed(() => lateInvoices.value.reduce((sum, i) => sum + i.balance, 0))
const dueSoonInvoices = computed(() => {
  const until = new Date().setHours(0, 0, 0, 0) + DUE_SOON_DAYS * DAY
  return invoices.value.filter((invoice) => !invoice.overdue && invoice.due.getTime() <= until)
})
const dueSoonAmount = computed(() => dueSoonInvoices.value.reduce((sum, i) => sum + i.balance, 0))

// Follow-up cards.
const paymentsDue = computed(() =>
  [...invoices.value].sort((a, b) => a.due.getTime() - b.due.getTime()).slice(0, 6),
)

const reorder = computed<ReorderRow[]>(() =>
  store.activeSuppliers
    .map((supplier) => ({
      supplierId: supplier.id,
      name: supplier.name,
      ...lowBySupplier.value.get(supplier.id)!,
    }))
    .filter((row) => row.low + row.out > 0)
    .sort((a, b) => b.out - a.out || b.low - a.low),
)

const bought30 = computed(() => rows.value.reduce((sum, row) => sum + row.bought, 0))
const spending = computed<BreakdownRow[]>(() =>
  rows.value
    .filter((row) => row.bought > 0)
    .sort((a, b) => b.bought - a.bought)
    .map((row) => ({
      key: String(row.id),
      label: row.name,
      amount: row.bought,
      count: purchasesStore.purchases.filter(
        (purchase) =>
          purchase.supplierId === row.id &&
          purchase.status === 'received' &&
          purchase.receivedAt!.getTime() >= since30,
      ).length,
    })),
)

// Filters.
const search = ref('')
const status = ref<SupplierStatus | 'all'>('all')
const statusOptions: SupplierStatus[] = ['clear', 'owes', 'dueSoon', 'overdue']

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
          (row.contact ?? '').toLowerCase().includes(query) ||
          row.categories.some((category) =>
            t(`products.categories.${category}`).toLowerCase().includes(query),
          ) ||
          (digits.length >= 2 && row.phone.replace(/\D/g, '').includes(digits))),
    )
    .sort(
      (a, b) =>
        Number(b.active) - Number(a.active) ||
        b.balance - a.balance ||
        a.name.localeCompare(b.name),
    )
})

// The grid keeps its page and sort while it lives: a new list starts it again on page 1.
const gridKey = computed(() => [search.value, status.value, store.suppliers.length].join('|'))

const listSection = ref<HTMLElement | null>(null)

function showStatus(value: SupplierStatus): void {
  resetFilters()
  status.value = value
  listSection.value?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

// Supplier panel: an existing supplier, or a new one (selectedId null).
const selectedId = ref<number | null>(null)
const sheetOpen = ref(false)
const selected = computed(() =>
  selectedId.value === null ? null : (store.find(selectedId.value) ?? null),
)

function openSupplier(id: number): void {
  selectedId.value = id
  sheetOpen.value = true
}

function newSupplier(): void {
  selectedId.value = null
  sheetOpen.value = true
}

const notice = ref<{ text: string; key: number } | null>(null)

function onSaved(supplier: SupplierRecord, created: boolean): void {
  selectedId.value = supplier.id
  notice.value = {
    text: t(created ? 'suppliers.notice.created' : 'suppliers.notice.updated', {
      name: supplier.name,
    }),
    key: Date.now(),
  }
  sheetOpen.value = false
}

function onPaid(id: number, amount: number): void {
  notice.value = {
    text: t('suppliers.notice.paid', { amount: money(amount), name: store.find(id)!.name }),
    key: Date.now(),
  }
}
</script>

<template>
  <main class="flex-1 bg-muted/30">
    <div class="space-y-6 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
      <!-- Title and actions -->
      <header class="flex flex-wrap items-end justify-between gap-4">
        <div class="space-y-1">
          <h1 class="text-2xl font-semibold tracking-tight">{{ t('suppliers.title') }}</h1>
          <p class="text-sm text-muted-foreground">{{ t('suppliers.description') }}</p>
        </div>
        <div class="flex flex-wrap gap-2">
          <RouterLink
            :to="{ name: 'purchase-new' }"
            class="flex h-10 items-center gap-2 rounded-lg border bg-card px-4 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          >
            <FontAwesomeIcon :icon="faCartPlus" class="size-3.5" />
            {{ t('suppliers.newPurchase') }}
          </RouterLink>
          <button
            type="button"
            class="flex h-10 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
            @click="newSupplier"
          >
            <FontAwesomeIcon :icon="faPlus" class="size-3.5" />
            {{ t('suppliers.newSupplier') }}
          </button>
        </div>
      </header>

      <p
        v-if="notice"
        :key="notice.key"
        role="status"
        class="flex items-center gap-2 rounded-lg bg-emerald-50 px-3 py-2 text-sm font-medium text-emerald-700 duration-300 animate-in fade-in slide-in-from-top-1"
      >
        <FontAwesomeIcon :icon="faTruckField" class="size-3.5" />
        <span class="flex-1">{{ notice.text }}</span>
        <button
          type="button"
          class="flex size-6 cursor-pointer items-center justify-center rounded-md outline-none hover:bg-black/5 focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('suppliers.form.close')"
          @click="notice = null"
        >
          <FontAwesomeIcon :icon="faXmark" class="size-3" />
        </button>
      </p>

      <!-- Key figures -->
      <section class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          :label="t('suppliers.stats.suppliers')"
          :value="number(activeCount)"
          :icon="faTruckField"
          :note="t('suppliers.stats.expected', expectedThisWeek)"
        />
        <StatCard
          :label="t('suppliers.stats.owed')"
          :value="money(owed)"
          :icon="faFileInvoiceDollar"
          :note="t('suppliers.stats.owedTo', owedTo)"
        />
        <button
          type="button"
          class="cursor-pointer rounded-xl text-start outline-none transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="showStatus('overdue')"
        >
          <StatCard
            :label="t('suppliers.stats.late')"
            :value="money(lateAmount)"
            :icon="faClock"
            :note="t('suppliers.stats.invoices', lateInvoices.length)"
          />
        </button>
        <button
          type="button"
          class="cursor-pointer rounded-xl text-start outline-none transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="showStatus('dueSoon')"
        >
          <StatCard
            :label="t('suppliers.stats.dueSoon')"
            :value="money(dueSoonAmount)"
            :icon="faCalendarDay"
            :note="t('suppliers.stats.invoices', dueSoonInvoices.length)"
          />
        </button>
      </section>

      <!-- Follow-up -->
      <section class="grid gap-4 lg:grid-cols-2 xl:grid-cols-3">
        <PaymentsDueCard :invoices="paymentsDue" @open="openSupplier" />
        <ReorderCard :rows="reorder" @open="openSupplier" />
        <BreakdownCard
          class="lg:col-span-2 xl:col-span-1"
          :title="t('suppliers.spending.title')"
          :description="t('suppliers.spending.description')"
          :rows="spending"
          :total="bought30"
        />
      </section>

      <!-- List -->
      <section ref="listSection" class="scroll-mt-4">
        <Card>
          <CardHeader>
            <CardTitle>{{ t('suppliers.list.title') }}</CardTitle>
            <CardDescription>{{ t('suppliers.list.description') }}</CardDescription>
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
                  :aria-label="t('suppliers.list.searchLabel')"
                  :placeholder="t('suppliers.list.search')"
                  class="h-9 w-full rounded-lg border bg-background ps-9 pe-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
                />
              </div>

              <Select v-model="status">
                <SelectTrigger
                  class="h-9 w-48 cursor-pointer"
                  :aria-label="t('suppliers.columns.status')"
                >
                  <SelectValue>{{
                    status === 'all'
                      ? t('suppliers.list.allStatuses')
                      : t(`suppliers.status.${status}`)
                  }}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">{{ t('suppliers.list.allStatuses') }}</SelectItem>
                  <SelectItem v-for="key in statusOptions" :key="key" :value="key">
                    {{ t(`suppliers.status.${key}`) }}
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
                {{ t('suppliers.list.reset') }}
              </button>

              <p class="ms-auto text-sm text-muted-foreground" aria-live="polite">
                {{ t('suppliers.list.count', filtered.length) }}
              </p>
            </div>

            <p
              v-if="store.state === 'loading'"
              role="status"
              class="flex items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-sm text-muted-foreground"
            >
              <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
              {{ t('suppliers.list.loading') }}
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
                {{ t('suppliers.list.retry') }}
              </button>
            </div>
            <div
              v-else-if="!store.suppliers.length"
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faTruckField" class="size-5" />
              </span>
              <p class="font-medium">{{ t('suppliers.list.firstTitle') }}</p>
              <p class="max-w-sm text-sm text-muted-foreground">
                {{ t('suppliers.list.firstText') }}
              </p>
              <button
                type="button"
                class="mt-1 flex h-9 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
                @click="newSupplier"
              >
                <FontAwesomeIcon :icon="faPlus" class="size-3.5" />
                {{ t('suppliers.list.firstAction') }}
              </button>
            </div>
            <SuppliersGrid
              v-else-if="filtered.length"
              :key="gridKey"
              :rows="filtered"
              :selected-id="selectedId"
              @open="openSupplier"
            />
            <div
              v-else
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faTruckField" class="size-5" />
              </span>
              <p class="font-medium">{{ t('suppliers.list.emptyTitle') }}</p>
              <p class="max-w-xs text-sm text-muted-foreground">
                {{ t('suppliers.list.emptyText') }}
              </p>
            </div>
          </CardContent>
        </Card>
      </section>
    </div>

    <SupplierSheet v-model:open="sheetOpen" :supplier="selected" @saved="onSaved" @paid="onPaid" />
  </main>
</template>
