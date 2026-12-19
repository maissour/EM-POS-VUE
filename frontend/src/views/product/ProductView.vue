<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faBarcode,
  faBoxesStacked,
  faCircleXmark,
  faMagnifyingGlass,
  faPlus,
  faRotateRight,
  faSackDollar,
  faSpinner,
  faTriangleExclamation,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import StatCard from '@/components/dashboard/StatCard.vue'
import ProductSheet from '@/components/products/ProductSheet.vue'
import ProductsGrid from '@/components/products/ProductsGrid.vue'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useBarcodeScanner } from '@/composables/useBarcodeScanner'
import { useFormat } from '@/composables/useFormat'
import type { ProductCategory } from '@/data/pos.mock'
import { describeCommonError } from '@/lib/api/describeError'
import { beep } from '@/lib/beep'
import {
  stockLevel,
  useProductsStore,
  type CatalogProduct,
  type StockLevel,
} from '@/stores/products'
import { useSalesStore } from '@/stores/sales'

/**
 * Product catalog: prices, margins and stock of everything the shop sells. Create and edit products,
 * correct the stock after a count. Scanning a barcode here opens that product, or starts a new one
 * with the barcode filled in (shared catalog: stores/products.ts, kept in the backend: /api/products).
 */
const { t } = useI18n()
const { money, number } = useFormat()
const store = useProductsStore()
const salesStore = useSalesStore()

// Recent sales tell how fast a product sells (product panel).
onMounted(() => Promise.all([store.load(), salesStore.load()]))

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('products.list.loadFailedTitle')) ?? {
        title: t('products.list.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const categories: ProductCategory[] = ['grocery', 'drinks', 'dairy', 'bakery', 'snacks', 'hygiene']

// Key figures (active products).
const active = computed(() => store.products.filter((product) => product.active))
const inactiveCount = computed(() => store.products.length - active.value.length)
const stockValue = computed(() =>
  active.value.reduce((sum, product) => sum + product.stock * product.cost, 0),
)
const retailValue = computed(() =>
  active.value.reduce((sum, product) => sum + product.stock * product.price, 0),
)
const lowCount = computed(() => active.value.filter((p) => stockLevel(p) === 'low').length)
const outCount = computed(() => active.value.filter((p) => stockLevel(p) === 'out').length)

// Filters.
const search = ref('')
const category = ref<ProductCategory | 'all'>('all')
const level = ref<StockLevel | 'all'>('all')
const state = ref<'all' | 'active' | 'inactive'>('all')

const filtersActive = computed(
  () =>
    search.value.trim() !== '' ||
    category.value !== 'all' ||
    level.value !== 'all' ||
    state.value !== 'all',
)

function resetFilters(): void {
  search.value = ''
  category.value = 'all'
  level.value = 'all'
  state.value = 'all'
}

/** Products matching every filter except the category (the category chips count from these). */
const matching = computed(() => {
  const query = search.value.trim().toLowerCase()
  return store.products.filter(
    (product) =>
      (level.value === 'all' || stockLevel(product) === level.value) &&
      (state.value === 'all' || product.active === (state.value === 'active')) &&
      (!query ||
        product.name.toLowerCase().includes(query) ||
        product.barcode?.includes(query) === true),
  )
})

const filtered = computed(() =>
  matching.value.filter(
    (product) => category.value === 'all' || product.category === category.value,
  ),
)

const categoryCount = (key: ProductCategory) =>
  matching.value.filter((product) => product.category === key).length

/** From the "Low stock" and "Out of stock" figures: list those products. */
function showLevel(value: StockLevel): void {
  resetFilters()
  level.value = value
  state.value = 'active'
  listSection.value?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

const listSection = ref<HTMLElement | null>(null)

// The grid keeps its page and sort while it lives: a new list starts it again on page 1.
const gridKey = computed(() =>
  [search.value, category.value, level.value, state.value, store.products.length].join('|'),
)

// Product panel: an existing product, or a new one (selectedId null).
const selectedId = ref<number | null>(null)
const newBarcode = ref<string | undefined>()
const sheetOpen = ref(false)
const selected = computed(() =>
  selectedId.value === null ? null : (store.find(selectedId.value) ?? null),
)

function openProduct(id: number): void {
  selectedId.value = id
  newBarcode.value = undefined
  sheetOpen.value = true
}

function newProduct(barcode?: string): void {
  selectedId.value = null
  newBarcode.value = barcode
  sheetOpen.value = true
}

const notice = ref<{ kind: 'ok' | 'info'; text: string; key: number } | null>(null)

function onSaved(product: CatalogProduct, created: boolean): void {
  selectedId.value = product.id
  notice.value = {
    kind: 'ok',
    text: t(created ? 'products.notice.created' : 'products.notice.updated', {
      name: product.name,
    }),
    key: Date.now(),
  }
  sheetOpen.value = false
}

// A scanned barcode opens its product, or a new product with that barcode.
useBarcodeScanner((code) => {
  if (sheetOpen.value || store.state !== 'ready') return
  const product = store.findByBarcode(code)
  beep(product ? 'ok' : 'error')
  if (product) openProduct(product.id)
  else {
    notice.value = { kind: 'info', text: t('products.notice.unknown', { code }), key: Date.now() }
    newProduct(code)
  }
})

const chipClass =
  'flex h-8 shrink-0 cursor-pointer items-center gap-1.5 rounded-full border px-3 text-sm font-medium outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50'
</script>

<template>
  <main class="flex-1 bg-muted/30">
    <div class="space-y-6 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
      <!-- Title and new product -->
      <header class="flex flex-wrap items-end justify-between gap-4">
        <div class="space-y-1">
          <h1 class="text-2xl font-semibold tracking-tight">{{ t('products.title') }}</h1>
          <p class="text-sm text-muted-foreground">{{ t('products.description') }}</p>
        </div>

        <div class="flex flex-wrap items-center gap-3">
          <p class="hidden items-center gap-1.5 text-sm text-muted-foreground md:flex">
            <FontAwesomeIcon :icon="faBarcode" class="size-3.5" />
            {{ t('products.scanHint') }}
          </p>
          <button
            type="button"
            class="flex h-10 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
            @click="newProduct()"
          >
            <FontAwesomeIcon :icon="faPlus" class="size-3.5" />
            {{ t('products.newProduct') }}
          </button>
        </div>
      </header>

      <p
        v-if="notice"
        :key="notice.key"
        role="status"
        class="flex items-center gap-2 rounded-lg px-3 py-2 text-sm font-medium duration-300 animate-in fade-in slide-in-from-top-1"
        :class="notice.kind === 'ok' ? 'bg-emerald-50 text-emerald-700' : 'bg-sky-50 text-sky-700'"
      >
        <FontAwesomeIcon
          :icon="notice.kind === 'ok' ? faBoxesStacked : faBarcode"
          class="size-3.5"
        />
        <span class="flex-1">{{ notice.text }}</span>
        <button
          type="button"
          class="flex size-6 cursor-pointer items-center justify-center rounded-md outline-none hover:bg-black/5 focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('products.form.close')"
          @click="notice = null"
        >
          <FontAwesomeIcon :icon="faXmark" class="size-3" />
        </button>
      </p>

      <!-- Key figures -->
      <section class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          :label="t('products.stats.products')"
          :value="number(active.length)"
          :icon="faBoxesStacked"
          :note="t('products.stats.inactive', inactiveCount)"
        />
        <StatCard
          :label="t('products.stats.stockValue')"
          :value="money(stockValue)"
          :icon="faSackDollar"
          :note="t('products.stats.retailValue', { amount: money(retailValue) })"
        />
        <button
          type="button"
          class="cursor-pointer rounded-xl text-start outline-none transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="showLevel('low')"
        >
          <StatCard
            :label="t('products.stats.low')"
            :value="number(lowCount)"
            :icon="faTriangleExclamation"
            :note="t('products.stats.showList')"
          />
        </button>
        <button
          type="button"
          class="cursor-pointer rounded-xl text-start outline-none transition-shadow hover:shadow-md focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="showLevel('out')"
        >
          <StatCard
            :label="t('products.stats.out')"
            :value="number(outCount)"
            :icon="faCircleXmark"
            :note="t('products.stats.showList')"
          />
        </button>
      </section>

      <!-- List -->
      <section ref="listSection" class="scroll-mt-4">
        <Card>
          <CardHeader>
            <CardTitle>{{ t('products.list.title') }}</CardTitle>
            <CardDescription>{{ t('products.list.description') }}</CardDescription>
          </CardHeader>
          <CardContent class="space-y-4">
            <!-- Categories -->
            <div
              class="-mx-1 flex gap-2 overflow-x-auto px-1 pb-1"
              role="group"
              :aria-label="t('products.columns.category')"
            >
              <button
                type="button"
                :aria-pressed="category === 'all'"
                :class="[
                  chipClass,
                  category === 'all'
                    ? 'border-primary bg-primary text-primary-foreground'
                    : 'bg-background hover:bg-muted',
                ]"
                @click="category = 'all'"
              >
                {{ t('products.list.allCategories') }}
                <span class="text-xs opacity-70 tabular-nums">{{ number(matching.length) }}</span>
              </button>
              <button
                v-for="key in categories"
                :key="key"
                type="button"
                :aria-pressed="category === key"
                :class="[
                  chipClass,
                  category === key
                    ? 'border-primary bg-primary text-primary-foreground'
                    : 'bg-background hover:bg-muted',
                ]"
                @click="category = key"
              >
                {{ t(`products.categories.${key}`) }}
                <span class="text-xs opacity-70 tabular-nums">{{
                  number(categoryCount(key))
                }}</span>
              </button>
            </div>

            <div class="flex flex-wrap items-center gap-3">
              <div class="relative min-w-60 flex-1 sm:max-w-sm">
                <FontAwesomeIcon
                  :icon="faMagnifyingGlass"
                  class="pointer-events-none absolute start-3 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
                />
                <input
                  v-model="search"
                  type="search"
                  :aria-label="t('products.list.searchLabel')"
                  :placeholder="t('products.list.search')"
                  class="h-9 w-full rounded-lg border bg-background ps-9 pe-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
                />
              </div>

              <Select v-model="level">
                <SelectTrigger
                  class="h-9 w-40 cursor-pointer"
                  :aria-label="t('products.columns.level')"
                >
                  <SelectValue>{{
                    level === 'all' ? t('products.list.allLevels') : t(`products.stock.${level}`)
                  }}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">{{ t('products.list.allLevels') }}</SelectItem>
                  <SelectItem v-for="key in ['ok', 'low', 'out']" :key="key" :value="key">
                    {{ t(`products.stock.${key}`) }}
                  </SelectItem>
                </SelectContent>
              </Select>

              <Select v-model="state">
                <SelectTrigger
                  class="h-9 w-40 cursor-pointer"
                  :aria-label="t('products.list.state')"
                >
                  <SelectValue>{{ t(`products.list.states.${state}`) }}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                  <SelectItem v-for="key in ['all', 'active', 'inactive']" :key="key" :value="key">
                    {{ t(`products.list.states.${key}`) }}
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
                {{ t('products.list.reset') }}
              </button>

              <p class="ms-auto text-sm text-muted-foreground" aria-live="polite">
                {{ t('products.list.count', filtered.length) }}
              </p>
            </div>

            <p
              v-if="store.state === 'loading'"
              role="status"
              class="flex items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-sm text-muted-foreground"
            >
              <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
              {{ t('products.list.loading') }}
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
                {{ t('products.list.retry') }}
              </button>
            </div>
            <div
              v-else-if="!store.products.length"
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faBoxesStacked" class="size-5" />
              </span>
              <p class="font-medium">{{ t('products.list.firstTitle') }}</p>
              <p class="max-w-sm text-sm text-muted-foreground">
                {{ t('products.list.firstText') }}
              </p>
              <button
                type="button"
                class="mt-1 flex h-9 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
                @click="newProduct()"
              >
                <FontAwesomeIcon :icon="faPlus" class="size-3.5" />
                {{ t('products.list.firstAction') }}
              </button>
            </div>
            <ProductsGrid
              v-else-if="filtered.length"
              :key="gridKey"
              :products="filtered"
              :selected-id="selectedId"
              @open="openProduct"
            />
            <div
              v-else
              class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
            >
              <span
                class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="faBoxesStacked" class="size-5" />
              </span>
              <p class="font-medium">{{ t('products.list.emptyTitle') }}</p>
              <p class="max-w-xs text-sm text-muted-foreground">
                {{ t('products.list.emptyText') }}
              </p>
            </div>
          </CardContent>
        </Card>
      </section>
    </div>

    <ProductSheet
      v-model:open="sheetOpen"
      :product="selected"
      :barcode="newBarcode"
      @saved="onSaved"
    />
  </main>
</template>
