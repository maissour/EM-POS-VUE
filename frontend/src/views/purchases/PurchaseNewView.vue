<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { onBeforeRouteLeave, RouterLink, useRoute, useRouter } from 'vue-router'
import { useEventListener } from '@vueuse/core'
import {
  faArrowLeft,
  faBarcode,
  faBoxesPacking,
  faCircleCheck,
  faCircleXmark,
  faFloppyDisk,
  faSpinner,
  faTruckFast,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import ScanBar from '@/components/pos/ScanBar.vue'
import PurchaseLinesGrid, { type DraftLine } from '@/components/purchases/PurchaseLinesGrid.vue'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useBarcodeScanner } from '@/composables/useBarcodeScanner'
import { useFormat } from '@/composables/useFormat'
import type { Product } from '@/data/pos.mock'
import { defaultCost } from '@/data/purchases.mock'
import { describeCommonError } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { beep } from '@/lib/beep'
import { stockLevel, useProductsStore } from '@/stores/products'
import { usePurchasesStore } from '@/stores/purchases'
import { useSuppliersStore } from '@/stores/suppliers'

/**
 * New purchase: goods bought from a supplier. Scan or search the products, check unit costs and
 * quantities, say whether the goods are here or still to be delivered, and how much is paid now.
 * Shortcuts: F2 = scan field, F9 = save. A scanner works even when the field is not focused.
 */
const { t } = useI18n()
const { money, number } = useFormat()
const store = usePurchasesStore()
const catalog = useProductsStore()
const router = useRouter()
const route = useRoute()
const suppliersStore = useSuppliersStore()

const supplierId = ref('')
const reference = ref('')
const delivery = ref<'received' | 'ordered'>('received')
const paid = ref('')

function isoDay(offsetDays: number): string {
  const date = new Date()
  date.setDate(date.getDate() + offsetDays)
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}
const expectedAt = ref(isoDay(1))

const supplier = computed(() =>
  suppliersStore.activeSuppliers.find((item) => String(item.id) === supplierId.value),
)

// Lines, newest first.
const lines = ref<DraftLine[]>([])
const lastLineId = ref<number | null>(null)

function addProduct(product: Product, quantity = 1): void {
  const index = lines.value.findIndex((line) => line.id === product.id)
  if (index >= 0) {
    const [line] = lines.value.splice(index, 1)
    line!.quantity += quantity
    line!.total = line!.quantity * line!.cost
    lines.value.unshift(line!)
  } else {
    const cost = catalog.find(product.id)?.cost ?? defaultCost(product)
    lines.value.unshift({
      id: product.id,
      name: product.name,
      barcode: product.barcode,
      cost,
      quantity,
      total: cost * quantity,
    })
  }
  lastLineId.value = product.id
  setStatus(
    'ok',
    quantity > 1
      ? t('pos.status.addedQty', { quantity, name: product.name })
      : t('pos.status.added', { name: product.name }),
  )
}

function setQuantity(id: number, quantity: number): void {
  if (quantity <= 0) return remove(id)
  const line = lines.value.find((item) => item.id === id)
  if (!line) return
  line.quantity = quantity
  line.total = line.quantity * line.cost
}

function setCost(id: number, cost: number): void {
  const line = lines.value.find((item) => item.id === id)
  if (!line) return
  line.cost = cost
  line.total = line.quantity * line.cost
}

function remove(id: number): void {
  lines.value = lines.value.filter((line) => line.id !== id)
  if (lastLineId.value === id) lastLineId.value = null
}

const total = computed(() => lines.value.reduce((sum, line) => sum + line.total, 0))
const units = computed(() => lines.value.reduce((sum, line) => sum + line.quantity, 0))

// Scanning, as on the selling screen.
const scanBar = ref<InstanceType<typeof ScanBar> | null>(null)
const focusScan = () => scanBar.value?.focus()
const status = ref<{ kind: 'ok' | 'error'; text: string; key: number } | null>(null)

function setStatus(kind: 'ok' | 'error', text: string): void {
  status.value = { kind, text, key: Date.now() }
  beep(kind)
}

/** Text from the scan field or the scanner: "barcode" or "quantity*barcode". */
function handleCode(text: string): void {
  const match = /^(\d{1,4})\s*[*xX×]\s*(.+)$/.exec(text)
  const quantity = match ? Number(match[1]) : 1
  const code = (match ? match[2]! : text).trim()
  const product = catalog.findByBarcode(code)
  if (product?.active) addProduct(product, quantity)
  else setStatus('error', t('pos.status.notFound', { code }))
}

useBarcodeScanner((code) => {
  handleCode(code)
  focusScan()
})

// Payment now: empty = nothing paid.
const paidValue = computed(() =>
  paid.value.trim() === '' ? 0 : Number(paid.value.replace(/\s/g, '').replace(',', '.')),
)
const remaining = computed(() =>
  Math.max(0, total.value - (Number.isFinite(paidValue.value) ? paidValue.value : 0)),
)

// Errors appear after the first save attempt, then follow the changes.
const tried = ref(false)
const errors = computed(() => {
  const list: string[] = []
  if (!supplier.value) list.push(t('purchases.form.errors.supplier'))
  if (!lines.value.length) list.push(t('purchases.form.errors.lines'))
  if (delivery.value === 'ordered' && (!expectedAt.value || expectedAt.value < isoDay(0)))
    list.push(t('purchases.form.errors.expected'))
  if (!Number.isFinite(paidValue.value) || paidValue.value < 0)
    list.push(t('purchases.form.errors.paidInvalid'))
  else if (paidValue.value > total.value && lines.value.length)
    list.push(t('purchases.form.errors.paidTooHigh', { total: money(total.value) }))
  return list
})

let saved = false
const saving = ref(false)
/** Why the backend refused the purchase (shown under the form errors). */
const saveError = ref('')

function describeSaveError(error: unknown): string {
  const common = describeCommonError(error, t('purchases.form.saveFailed'))
  if (common) return common.message
  if (isApiError(error) && (error.status === 400 || error.status === 404)) {
    // A supplier set inactive or a product changed meanwhile: show the lists as they are now.
    void suppliersStore.load(true)
    void catalog.load(true)
    return t('purchases.form.errors.refused')
  }
  return t('errors.generic')
}

async function save(): Promise<void> {
  if (saving.value) return
  tried.value = true
  saveError.value = ''
  if (errors.value.length) {
    beep('error')
    return
  }
  saving.value = true
  let purchase
  try {
    purchase = await store.add({
      supplierId: supplier.value!.id,
      reference: reference.value.trim() || null,
      lines: lines.value.map((line) => ({
        productId: line.id,
        name: line.name,
        barcode: line.barcode,
        cost: line.cost,
        quantity: line.quantity,
        total: line.total,
      })),
      received: delivery.value === 'received',
      expectedAt: delivery.value === 'ordered' ? new Date(`${expectedAt.value}T00:00:00`) : null,
      paid: paidValue.value,
    })
  } catch (error) {
    saveError.value = describeSaveError(error)
    beep('error')
    return
  } finally {
    saving.value = false
  }
  saved = true
  router.push({ name: 'purchases', query: { open: String(purchase.id) } })
}

// Leaving with products entered and not saved: ask first.
onBeforeRouteLeave(() => {
  if (saved || !lines.value.length) return true
  return window.confirm(t('purchases.form.leaveConfirm'))
})

useEventListener(window, 'keydown', (event: KeyboardEvent) => {
  if (event.key === 'F2') {
    event.preventDefault()
    focusScan()
  } else if (event.key === 'F9') {
    event.preventDefault()
    void save()
  }
})

// A cash-on-delivery supplier is paid in full when the goods arrive.
watch([supplier, total, delivery], () => {
  if (supplier.value?.paymentTermDays === 0 && delivery.value === 'received')
    paid.value = total.value ? String(total.value) : ''
})

/**
 * From the Supplier page: ?supplier=<id> chooses the supplier; with &restock=1 the order starts with
 * that supplier's low and out-of-stock products, enough to reach twice their alert threshold.
 */
function startFromQuery(): void {
  const chosen = suppliersStore.activeSuppliers.find(
    (item) => String(item.id) === String(route.query.supplier ?? ''),
  )
  if (!chosen) return
  supplierId.value = String(chosen.id)
  if (route.query.restock !== '1') return
  delivery.value = 'ordered'
  const toOrder = catalog.activeProducts.filter(
    (product) => chosen.categories.includes(product.category) && stockLevel(product) !== 'ok',
  )
  for (const product of toOrder) {
    lines.value.push({
      id: product.id,
      name: product.name,
      barcode: product.barcode,
      cost: product.cost,
      quantity: Math.max(1, product.minStock * 2 - product.stock),
      total: product.cost * Math.max(1, product.minStock * 2 - product.stock),
    })
  }
  // No beep: nothing was scanned.
  if (toOrder.length)
    status.value = { kind: 'ok', text: t('purchases.form.restocked', toOrder.length), key: 0 }
}
// Suppliers and products come from the backend: start once both are here.
void Promise.all([suppliersStore.load(), catalog.load()]).then(startFromQuery)

onMounted(focusScan)

const choiceClass =
  'flex flex-1 cursor-pointer flex-col items-center gap-1 rounded-xl border px-3 py-2.5 text-sm font-medium outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50'
const chipClass =
  'cursor-pointer rounded-md border bg-background px-2 py-1 text-xs font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50'
</script>

<template>
  <main class="flex flex-1 flex-col gap-4 bg-muted/30 p-4 lg:h-svh lg:flex-row lg:p-6">
    <!-- Left: supplier, scanning and products -->
    <section class="flex min-w-0 flex-1 flex-col gap-4 lg:min-h-0">
      <header class="flex items-center gap-3">
        <RouterLink
          :to="{ name: 'purchases' }"
          class="flex size-9 shrink-0 items-center justify-center rounded-lg border bg-card text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('purchases.form.back')"
          :title="t('purchases.form.back')"
        >
          <FontAwesomeIcon :icon="faArrowLeft" class="size-3.5 rtl:-scale-x-100" />
        </RouterLink>
        <div class="min-w-0">
          <h1 class="text-xl font-semibold tracking-tight">{{ t('purchases.form.title') }}</h1>
          <p class="text-sm text-muted-foreground">{{ t('purchases.form.description') }}</p>
        </div>
      </header>

      <div class="grid gap-3 sm:grid-cols-2">
        <div class="space-y-1.5">
          <label class="text-sm font-medium" for="purchase-supplier">
            {{ t('purchases.columns.supplier') }}
          </label>
          <Select v-model="supplierId">
            <SelectTrigger
              id="purchase-supplier"
              class="h-10 w-full cursor-pointer bg-card"
              :aria-invalid="(tried && !supplier) || undefined"
            >
              <SelectValue>
                <span v-if="supplier">{{ supplier.name }}</span>
                <span v-else class="text-muted-foreground">
                  {{ t('purchases.form.chooseSupplier') }}
                </span>
              </SelectValue>
            </SelectTrigger>
            <SelectContent>
              <SelectItem
                v-for="item in suppliersStore.activeSuppliers"
                :key="item.id"
                :value="String(item.id)"
              >
                {{ item.name }}
              </SelectItem>
            </SelectContent>
          </Select>
          <p
            v-if="suppliersStore.state === 'ready' && !suppliersStore.activeSuppliers.length"
            class="text-xs text-muted-foreground"
          >
            {{ t('purchases.form.noSuppliers') }}
            <RouterLink
              :to="{ name: 'suppliers' }"
              class="font-medium text-primary hover:underline"
            >
              {{ t('purchases.form.addSupplier') }}
            </RouterLink>
          </p>
        </div>
        <div class="space-y-1.5">
          <label class="text-sm font-medium" for="purchase-reference">
            {{ t('purchases.form.reference') }}
            <span class="font-normal text-muted-foreground">{{
              t('purchases.form.optional')
            }}</span>
          </label>
          <input
            id="purchase-reference"
            v-model="reference"
            type="text"
            autocomplete="off"
            :placeholder="t('purchases.form.referencePlaceholder')"
            class="h-10 w-full rounded-lg border bg-card px-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
          />
        </div>
      </div>

      <div class="space-y-2">
        <ScanBar
          ref="scanBar"
          :products="catalog.activeProducts"
          :price-of="(product) => catalog.find(product.id)?.cost ?? defaultCost(product)"
          @submit="handleCode"
          @pick="addProduct"
        />
        <p
          :key="status?.key"
          class="flex min-h-5 items-center gap-2 text-sm"
          :class="
            status?.kind === 'error'
              ? 'text-destructive'
              : status
                ? 'text-emerald-700'
                : 'text-muted-foreground'
          "
          role="status"
        >
          <FontAwesomeIcon
            :icon="status?.kind === 'error' ? faCircleXmark : status ? faCircleCheck : faBarcode"
            class="size-3.5 shrink-0"
          />
          {{ status?.text ?? t('purchases.form.scanHint') }}
        </p>
      </div>

      <div class="flex min-h-0 flex-1 flex-col gap-2">
        <h2 class="text-sm font-medium text-muted-foreground">
          {{ t('purchases.details.products') }}
        </h2>
        <PurchaseLinesGrid
          :lines="lines"
          :last-line-id="lastLineId"
          @set-quantity="setQuantity"
          @set-cost="setCost"
          @remove="remove"
        />
      </div>
    </section>

    <!-- Right: delivery, payment, save -->
    <aside
      class="flex flex-col gap-5 rounded-2xl bg-card p-5 ring-1 ring-foreground/10 lg:w-96 lg:shrink-0 lg:overflow-y-auto"
    >
      <div class="rounded-xl bg-muted/60 p-4">
        <dl class="space-y-1.5 text-sm">
          <div class="flex justify-between">
            <dt class="text-muted-foreground">{{ t('purchases.form.lines') }}</dt>
            <dd class="tabular-nums">{{ number(lines.length) }}</dd>
          </div>
          <div class="flex justify-between">
            <dt class="text-muted-foreground">{{ t('purchases.columns.items') }}</dt>
            <dd class="tabular-nums">{{ number(units) }}</dd>
          </div>
        </dl>
        <p class="mt-3 text-xs text-muted-foreground">{{ t('purchases.details.total') }}</p>
        <p class="text-3xl font-bold tracking-tight tabular-nums">{{ money(total) }}</p>
      </div>

      <fieldset class="space-y-2">
        <legend class="mb-2 text-sm font-medium">{{ t('purchases.form.delivery') }}</legend>
        <div class="flex gap-2" role="radiogroup" :aria-label="t('purchases.form.delivery')">
          <button
            type="button"
            role="radio"
            :aria-checked="delivery === 'received'"
            :class="[
              choiceClass,
              delivery === 'received'
                ? 'border-primary bg-primary text-primary-foreground'
                : 'hover:bg-muted',
            ]"
            @click="delivery = 'received'"
          >
            <FontAwesomeIcon :icon="faBoxesPacking" class="size-4" />
            {{ t('purchases.form.receivedNow') }}
          </button>
          <button
            type="button"
            role="radio"
            :aria-checked="delivery === 'ordered'"
            :class="[
              choiceClass,
              delivery === 'ordered'
                ? 'border-primary bg-primary text-primary-foreground'
                : 'hover:bg-muted',
            ]"
            @click="delivery = 'ordered'"
          >
            <FontAwesomeIcon :icon="faTruckFast" class="size-4" />
            {{ t('purchases.form.toDeliver') }}
          </button>
        </div>
        <p class="text-xs text-muted-foreground">
          {{
            delivery === 'received'
              ? t('purchases.form.receivedHint')
              : t('purchases.form.orderedHint')
          }}
        </p>
        <div v-if="delivery === 'ordered'" class="space-y-1.5 pt-1">
          <label for="purchase-expected" class="text-sm font-medium">
            {{ t('purchases.details.expectedOn') }}
          </label>
          <input
            id="purchase-expected"
            v-model="expectedAt"
            type="date"
            :min="isoDay(0)"
            class="h-10 w-full rounded-lg border bg-background px-3 text-sm outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
          />
        </div>
      </fieldset>

      <div class="space-y-2">
        <label for="purchase-paid" class="text-sm font-medium">{{
          t('purchases.form.paidNow')
        }}</label>
        <input
          id="purchase-paid"
          v-model="paid"
          type="text"
          inputmode="decimal"
          autocomplete="off"
          :placeholder="money(0)"
          class="h-10 w-full rounded-lg border bg-background px-3 text-sm tabular-nums outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
        />
        <div class="flex flex-wrap gap-1.5">
          <button type="button" :class="chipClass" @click="paid = ''">
            {{ t('purchases.form.payNothing') }}
          </button>
          <button type="button" :class="chipClass" :disabled="!total" @click="paid = String(total)">
            {{ t('purchases.form.payAll') }}
          </button>
        </div>
        <div
          class="flex items-center justify-between rounded-lg px-3 py-2 text-sm"
          :class="remaining > 0 ? 'bg-amber-50 text-amber-800' : 'bg-emerald-50 text-emerald-700'"
        >
          <span>{{ t('purchases.form.remaining') }}</span>
          <span class="font-semibold tabular-nums">{{ money(remaining) }}</span>
        </div>
        <p v-if="supplier && remaining > 0" class="text-xs text-muted-foreground">
          {{
            supplier.paymentTermDays
              ? t('purchases.form.termHint', { days: supplier.paymentTermDays })
              : t('purchases.details.cashOnDelivery')
          }}
        </p>
      </div>

      <div class="mt-auto space-y-3">
        <ul
          v-if="tried && errors.length"
          class="space-y-1 rounded-lg bg-destructive/10 p-3 text-sm text-destructive"
          role="alert"
        >
          <li v-for="error in errors" :key="error" class="flex items-start gap-2">
            <FontAwesomeIcon :icon="faCircleXmark" class="mt-0.5 size-3.5 shrink-0" />
            {{ error }}
          </li>
        </ul>
        <p
          v-else-if="saveError"
          class="flex items-start gap-2 rounded-lg bg-destructive/10 p-3 text-sm text-destructive"
          role="alert"
        >
          <FontAwesomeIcon :icon="faCircleXmark" class="mt-0.5 size-3.5 shrink-0" />
          {{ saveError }}
        </p>
        <button
          type="button"
          :disabled="saving"
          class="flex h-12 w-full cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60"
          @click="save"
        >
          <FontAwesomeIcon
            :icon="saving ? faSpinner : faFloppyDisk"
            class="size-3.5"
            :class="saving && 'animate-spin'"
          />
          {{ saving ? t('purchases.form.saving') : t('purchases.form.save') }}
          <kbd
            class="rounded-md bg-primary-foreground/15 px-1.5 py-0.5 font-mono text-[0.7rem]"
            dir="ltr"
          >
            F9
          </kbd>
        </button>
      </div>
    </aside>
  </main>
</template>
