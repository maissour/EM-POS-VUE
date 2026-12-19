<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faBarcode,
  faBoxesStacked,
  faCircleXmark,
  faClipboardCheck,
  faFloppyDisk,
  faSpinner,
  faTriangleExclamation,
  faWandMagicSparkles,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import {
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogOverlay,
  DialogPortal,
  DialogRoot,
  DialogTitle,
} from 'reka-ui'

import StockBadge from '@/components/products/StockBadge.vue'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useFormat } from '@/composables/useFormat'
import type { ProductCategory } from '@/data/pos.mock'
import { describeCommonError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { internalEan13, isValidEan13 } from '@/lib/ean13'
import {
  stockLevel,
  useProductsStore,
  type CatalogProduct,
  type ProductInput,
} from '@/stores/products'
import { useSalesStore } from '@/stores/sales'

/**
 * Side panel to create a product (product = null) or edit one: name, barcode, category, prices,
 * stock alert, and whether it is sold at the till. For an existing product it also shows how fast it
 * sells and lets you correct the stock after a count. Saves and counts go to the backend from here;
 * `saved` tells the page once a save is done.
 */
const props = defineProps<{
  product: CatalogProduct | null
  /** Barcode to start a new product with (scanned on the Product page). */
  barcode?: string
}>()
const open = defineModel<boolean>('open', { required: true })
const emit = defineEmits<{
  saved: [product: CatalogProduct, created: boolean]
}>()

const { t } = useI18n()
const { money, number, percent, daysAgo } = useFormat()
const store = useProductsStore()
const salesStore = useSalesStore()

const categories: ProductCategory[] = ['grocery', 'drinks', 'dairy', 'bakery', 'snacks', 'hygiene']

const form = reactive({
  name: '',
  reference: '',
  barcode: '',
  category: '' as ProductCategory | '',
  cost: '',
  price: '',
  stock: '',
  minStock: '',
  active: true,
})
const tried = ref(false)
const counted = ref('')

function fill(): void {
  const product = props.product
  form.name = product?.name ?? ''
  form.reference = product?.reference ?? ''
  form.barcode = product?.barcode ?? props.barcode ?? ''
  form.category = product?.category ?? ''
  form.cost = product ? String(product.cost) : ''
  form.price = product ? String(product.price) : ''
  form.stock = product ? String(product.stock) : '0'
  form.minStock = product ? String(product.minStock) : '10'
  form.active = product?.active ?? true
  tried.value = false
  counted.value = ''
  countError.value = ''
  clearServerErrors()
}

watch(
  [open, () => props.product?.id, () => props.barcode],
  () => {
    if (open.value) fill()
  },
  { immediate: true },
)

const toNumber = (value: string) => Number(value.replace(/\s/g, '').replace(',', '.'))
const cost = computed(() => toNumber(form.cost))
const price = computed(() => toNumber(form.price))
const margin = computed(() =>
  Number.isFinite(cost.value) && price.value > 0 ? (price.value - cost.value) / price.value : null,
)

type Field = 'name' | 'barcode' | 'category' | 'cost' | 'price' | 'stock' | 'minStock'

const errors = computed(() => {
  const result: Partial<Record<Field, string>> = {}
  if (!form.name.trim()) result.name = t('products.form.errors.name')
  const code = form.barcode.trim()
  if (code) {
    if (!/^\d{8,14}$/.test(code)) result.barcode = t('products.form.errors.barcodeFormat')
    else if (code.length === 13 && !isValidEan13(code))
      result.barcode = t('products.form.errors.barcodeChecksum')
    else {
      const other = store.findByBarcode(code)
      if (other && other.id !== props.product?.id)
        result.barcode = t('products.form.errors.barcodeTaken', { name: other.name })
    }
  }
  if (!form.category) result.category = t('products.form.errors.category')
  if (form.cost.trim() === '' || !Number.isFinite(cost.value) || cost.value < 0)
    result.cost = t('products.form.errors.cost')
  if (!Number.isFinite(price.value) || price.value <= 0)
    result.price = t('products.form.errors.price')
  const stock = toNumber(form.stock)
  if (!props.product && (!Number.isInteger(stock) || stock < 0))
    result.stock = t('products.form.errors.quantity')
  const minStock = toNumber(form.minStock)
  if (!Number.isInteger(minStock) || minStock < 0)
    result.minStock = t('products.form.errors.quantity')
  return result
})

// Refusals from the backend: on a field (until it is changed), or for the whole form.
const serverErrors = reactive<Partial<Record<Field, string>>>({})
const saveError = ref<ErrorMessage | null>(null)
const saving = ref(false)

function clearServerErrors(): void {
  for (const key of Object.keys(serverErrors) as Field[]) delete serverErrors[key]
  saveError.value = null
}

// A field changed by hand no longer shows what the server said about its old value.
watch(
  () => ({ ...form }),
  (now, before) => {
    for (const field of Object.keys(serverErrors) as Field[]) {
      if (now[field] !== before[field]) delete serverErrors[field]
    }
  },
)

const show = (field: Field) =>
  serverErrors[field] ?? (tried.value ? errors.value[field] : undefined)

// SaveProductRequest properties, as named in ValidationProblemDetails.errors (lower-cased).
const SERVER_FIELDS: Record<string, Field> = {
  description: 'name',
  barcode: 'barcode',
  category: 'category',
  purchaseprice: 'cost',
  retailsellprice: 'price',
  stocklevel: 'stock',
  minstocklevel: 'minStock',
}

async function onSaveFailed(error: unknown): Promise<void> {
  const title = t('products.form.saveFailedTitle')
  if (isApiError(error) && error.status === 409) {
    // Another product has this barcode (perhaps saved from another till): reload to name it.
    await store.load(true)
    const other = store.findByBarcode(form.barcode.trim())
    serverErrors.barcode =
      other && other.id !== props.product?.id
        ? t('products.form.errors.barcodeTaken', { name: other.name })
        : t('products.form.errors.barcodeTakenOther')
    return
  }
  if (isApiError(error) && error.status === 400) {
    let mapped = false
    for (const [key, messages] of Object.entries(error.problem?.errors ?? {})) {
      const field = SERVER_FIELDS[key.toLowerCase()]
      if (field && messages[0]) {
        serverErrors[field] = messages[0]
        mapped = true
      }
    }
    if (!mapped) saveError.value = { title, message: error.message }
    return
  }
  if (isApiError(error) && error.status === 404) {
    saveError.value = { title, message: t('products.form.notFound') }
    void store.load(true)
    return
  }
  saveError.value = describeCommonError(error, title) ?? { title, message: t('errors.generic') }
}

function generateBarcode(): void {
  let sequence = store.products.filter((product) => product.barcode?.startsWith('200')).length + 1
  while (store.findByBarcode(internalEan13(sequence))) sequence++
  form.barcode = internalEan13(sequence)
}

async function save(): Promise<void> {
  if (saving.value) return
  tried.value = true
  clearServerErrors()
  if (Object.keys(errors.value).length) return
  const input: ProductInput = {
    name: form.name.trim(),
    reference: form.reference.trim() || null,
    barcode: form.barcode.trim() || null,
    category: form.category as ProductCategory,
    cost: cost.value,
    price: price.value,
    stock: props.product ? props.product.stock : toNumber(form.stock),
    minStock: toNumber(form.minStock),
    active: form.active,
  }
  const id = props.product?.id ?? null
  saving.value = true
  try {
    const saved = id === null ? await store.add(input) : await store.update(id, input)
    emit('saved', saved, id === null)
  } catch (error) {
    await onSaveFailed(error)
  } finally {
    saving.value = false
  }
}

// Sales of the last 30 days (completed tickets), to see how long the stock will last.
const soldLast30 = computed(() => {
  const id = props.product?.id
  if (!id) return 0
  const since = Date.now() - 30 * 86_400_000
  return salesStore.sales
    .filter((sale) => sale.status === 'completed' && sale.date.getTime() >= since)
    .flatMap((sale) => sale.lines)
    .filter((line) => line.productId === id)
    .reduce((sum, line) => sum + line.quantity, 0)
})
const daysLeft = computed(() =>
  props.product && soldLast30.value
    ? Math.floor(props.product.stock / (soldLast30.value / 30))
    : null,
)

// Stock count: the quantity found on the shelves replaces the recorded one.
const countedValue = computed(() => toNumber(counted.value))
const countValid = computed(
  () =>
    counted.value.trim() !== '' && Number.isInteger(countedValue.value) && countedValue.value >= 0,
)
const countDifference = computed(() =>
  props.product && countValid.value ? countedValue.value - props.product.stock : 0,
)

const counting = ref(false)
const countError = ref('')
watch(counted, () => (countError.value = ''))

async function applyCount(): Promise<void> {
  if (!props.product || !countValid.value || counting.value) return
  counting.value = true
  try {
    await store.countStock(props.product.id, countedValue.value)
    counted.value = ''
  } catch (error) {
    countError.value =
      describeCommonError(error, t('products.form.countFailed'))?.message ??
      t('products.form.countFailed')
  } finally {
    counting.value = false
  }
}

const fieldClass =
  'h-10 w-full rounded-lg border bg-background px-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive aria-invalid:ring-destructive/20'
const labelClass = 'text-sm font-medium'
const errorClass = 'flex items-center gap-1.5 text-xs text-destructive'
</script>

<template>
  <DialogRoot v-model:open="open">
    <DialogPortal>
      <DialogOverlay
        class="fixed inset-0 z-50 bg-black/30 data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:animate-in data-[state=open]:fade-in-0"
      />
      <DialogContent
        class="fixed inset-y-0 end-0 z-50 flex w-full max-w-lg flex-col bg-card shadow-2xl ring-1 ring-foreground/10 duration-300 outline-none data-[state=closed]:animate-out data-[state=closed]:slide-out-to-end data-[state=open]:animate-in data-[state=open]:slide-in-from-end"
      >
        <header class="flex items-start justify-between gap-4 border-b p-5">
          <div class="min-w-0 space-y-1">
            <DialogTitle class="truncate text-lg font-semibold">
              {{ product ? product.name : t('products.form.newTitle') }}
            </DialogTitle>
            <DialogDescription class="text-sm text-muted-foreground">
              {{
                product
                  ? t('products.form.editDescription', { when: daysAgo(product.updatedAt) })
                  : t('products.form.newDescription')
              }}
            </DialogDescription>
          </div>
          <DialogClose
            class="flex size-8 shrink-0 cursor-pointer items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
            :aria-label="t('products.form.close')"
          >
            <FontAwesomeIcon :icon="faXmark" class="size-4" />
          </DialogClose>
        </header>

        <form
          id="product-form"
          class="flex-1 space-y-5 overflow-y-auto p-5"
          novalidate
          @submit.prevent="save"
        >
          <!-- Stock overview of an existing product -->
          <section v-if="product" class="space-y-3 rounded-xl bg-muted/60 p-4">
            <div class="flex items-center justify-between gap-3">
              <div>
                <p class="text-xs text-muted-foreground">{{ t('products.form.inStock') }}</p>
                <p class="text-2xl font-bold tabular-nums">{{ number(product.stock) }}</p>
              </div>
              <StockBadge :level="stockLevel(product)" />
            </div>
            <dl class="grid grid-cols-2 gap-3 text-sm">
              <div>
                <dt class="text-xs text-muted-foreground">{{ t('products.form.sold30') }}</dt>
                <dd class="font-medium tabular-nums">{{ number(soldLast30) }}</dd>
              </div>
              <div>
                <dt class="text-xs text-muted-foreground">{{ t('products.form.lasts') }}</dt>
                <dd class="font-medium">
                  {{ daysLeft === null ? '—' : t('products.form.days', daysLeft) }}
                </dd>
              </div>
            </dl>

            <div class="space-y-1.5 border-t pt-3">
              <label for="product-count" :class="labelClass">{{ t('products.form.count') }}</label>
              <div class="flex gap-2">
                <input
                  id="product-count"
                  v-model="counted"
                  type="text"
                  inputmode="numeric"
                  autocomplete="off"
                  :placeholder="t('products.form.countPlaceholder')"
                  :class="fieldClass"
                  @keydown.enter.prevent="applyCount"
                />
                <button
                  type="button"
                  class="flex h-10 shrink-0 cursor-pointer items-center gap-2 rounded-lg border bg-background px-3 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-default disabled:opacity-50"
                  :disabled="!countValid || countDifference === 0 || counting"
                  @click="applyCount"
                >
                  <FontAwesomeIcon
                    :icon="counting ? faSpinner : faClipboardCheck"
                    :class="['size-3.5', { 'animate-spin': counting }]"
                  />
                  {{ t('products.form.applyCount') }}
                </button>
              </div>
              <p v-if="countError" role="alert" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ countError }}
              </p>
              <p v-else class="text-xs text-muted-foreground" aria-live="polite">
                <template v-if="countValid && countDifference !== 0">
                  {{
                    countDifference > 0
                      ? t('products.form.countMore', { n: number(countDifference) })
                      : t('products.form.countLess', { n: number(-countDifference) })
                  }}
                </template>
                <template v-else>{{ t('products.form.countHint') }}</template>
              </p>
            </div>
          </section>

          <div class="space-y-1.5">
            <label for="product-name" :class="labelClass">{{ t('products.form.name') }}</label>
            <input
              id="product-name"
              v-model="form.name"
              type="text"
              autocomplete="off"
              :placeholder="t('products.form.namePlaceholder')"
              :class="fieldClass"
              :aria-invalid="!!show('name') || undefined"
            />
            <p v-if="show('name')" :class="errorClass">
              <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('name') }}
            </p>
          </div>

          <div class="space-y-1.5">
            <label for="product-barcode" :class="labelClass">
              {{ t('products.form.barcode') }}
              <span class="font-normal text-muted-foreground">{{
                t('products.form.optional')
              }}</span>
            </label>
            <div class="flex gap-2">
              <div class="relative flex-1" dir="ltr">
                <FontAwesomeIcon
                  :icon="faBarcode"
                  class="pointer-events-none absolute start-3 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
                />
                <input
                  id="product-barcode"
                  v-model="form.barcode"
                  type="text"
                  inputmode="numeric"
                  autocomplete="off"
                  dir="ltr"
                  :placeholder="t('products.form.barcodePlaceholder')"
                  :class="[fieldClass, 'ps-9']"
                  :aria-invalid="!!show('barcode') || undefined"
                  aria-describedby="product-barcode-help"
                  @keydown.enter.prevent
                />
              </div>
              <button
                type="button"
                class="flex h-10 shrink-0 cursor-pointer items-center gap-2 rounded-lg border bg-background px-3 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
                @click="generateBarcode"
              >
                <FontAwesomeIcon :icon="faWandMagicSparkles" class="size-3.5" />
                {{ t('products.form.generate') }}
              </button>
            </div>
            <p v-if="show('barcode')" :class="errorClass">
              <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('barcode') }}
            </p>
            <p v-else id="product-barcode-help" class="text-xs text-muted-foreground">
              {{ t('products.form.barcodeHint') }}
            </p>
          </div>

          <div class="space-y-1.5">
            <label for="product-reference" :class="labelClass">
              {{ t('products.form.reference') }}
              <span class="font-normal text-muted-foreground">{{
                t('products.form.optional')
              }}</span>
            </label>
            <input
              id="product-reference"
              v-model="form.reference"
              type="text"
              autocomplete="off"
              dir="ltr"
              maxlength="50"
              :class="[fieldClass, 'rtl:text-right']"
            />
          </div>

          <div class="space-y-1.5">
            <label for="product-category" :class="labelClass">
              {{ t('products.columns.category') }}
            </label>
            <Select v-model="form.category">
              <SelectTrigger
                id="product-category"
                class="h-10 w-full cursor-pointer"
                :aria-invalid="!!show('category') || undefined"
              >
                <SelectValue>
                  <span v-if="form.category">{{ t(`products.categories.${form.category}`) }}</span>
                  <span v-else class="text-muted-foreground">
                    {{ t('products.form.chooseCategory') }}
                  </span>
                </SelectValue>
              </SelectTrigger>
              <SelectContent>
                <SelectItem v-for="key in categories" :key="key" :value="key">
                  {{ t(`products.categories.${key}`) }}
                </SelectItem>
              </SelectContent>
            </Select>
            <p v-if="show('category')" :class="errorClass">
              <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('category') }}
            </p>
          </div>

          <div class="grid grid-cols-2 gap-3">
            <div class="space-y-1.5">
              <label for="product-cost" :class="labelClass">{{ t('products.columns.cost') }}</label>
              <input
                id="product-cost"
                v-model="form.cost"
                type="text"
                inputmode="decimal"
                autocomplete="off"
                :placeholder="money(0)"
                :class="[fieldClass, 'tabular-nums']"
                :aria-invalid="!!show('cost') || undefined"
              />
              <p v-if="show('cost')" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('cost') }}
              </p>
            </div>
            <div class="space-y-1.5">
              <label for="product-price" :class="labelClass">{{
                t('products.columns.price')
              }}</label>
              <input
                id="product-price"
                v-model="form.price"
                type="text"
                inputmode="decimal"
                autocomplete="off"
                :placeholder="money(0)"
                :class="[fieldClass, 'tabular-nums']"
                :aria-invalid="!!show('price') || undefined"
              />
              <p v-if="show('price')" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('price') }}
              </p>
            </div>
          </div>
          <p
            v-if="margin !== null"
            class="-mt-2 rounded-lg px-3 py-2 text-sm"
            :class="margin < 0 ? 'bg-red-50 text-red-700' : 'bg-muted/60 text-muted-foreground'"
          >
            {{
              margin < 0
                ? t('products.form.loss', { amount: money(cost - price) })
                : t('products.form.margin', {
                    amount: money(price - cost),
                    percent: percent(margin),
                  })
            }}
          </p>

          <div class="grid grid-cols-2 gap-3">
            <div v-if="!product" class="space-y-1.5">
              <label for="product-stock" :class="labelClass">{{
                t('products.form.openingStock')
              }}</label>
              <input
                id="product-stock"
                v-model="form.stock"
                type="text"
                inputmode="numeric"
                autocomplete="off"
                :class="[fieldClass, 'tabular-nums']"
                :aria-invalid="!!show('stock') || undefined"
              />
              <p v-if="show('stock')" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('stock') }}
              </p>
            </div>
            <div class="space-y-1.5" :class="product && 'col-span-2'">
              <label for="product-min" :class="labelClass">{{ t('products.form.minStock') }}</label>
              <input
                id="product-min"
                v-model="form.minStock"
                type="text"
                inputmode="numeric"
                autocomplete="off"
                :class="[fieldClass, 'tabular-nums']"
                :aria-invalid="!!show('minStock') || undefined"
                aria-describedby="product-min-help"
              />
              <p v-if="show('minStock')" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('minStock') }}
              </p>
            </div>
          </div>
          <p id="product-min-help" class="-mt-3 text-xs text-muted-foreground">
            {{ t('products.form.minStockHint') }}
          </p>

          <label
            class="flex cursor-pointer items-start gap-3 rounded-xl border p-4 has-focus-visible:ring-3 has-focus-visible:ring-ring/50"
          >
            <input v-model="form.active" type="checkbox" class="peer sr-only" />
            <span
              class="relative mt-0.5 h-5 w-9 shrink-0 rounded-full bg-muted-foreground/30 transition-colors peer-checked:bg-primary after:absolute after:top-0.5 after:start-0.5 after:size-4 after:rounded-full after:bg-white after:shadow-sm after:transition-transform peer-checked:after:translate-x-4 rtl:peer-checked:after:-translate-x-4"
              aria-hidden="true"
            />
            <span>
              <span class="block text-sm font-medium">{{ t('products.form.active') }}</span>
              <span class="block text-xs text-muted-foreground">{{
                t('products.form.activeHint')
              }}</span>
            </span>
          </label>
        </form>

        <div
          v-if="saveError"
          role="alert"
          class="mx-5 mb-3 flex items-start gap-2 rounded-lg bg-destructive/10 px-3 py-2 text-sm text-destructive"
        >
          <FontAwesomeIcon :icon="faTriangleExclamation" class="mt-0.5 size-3.5 shrink-0" />
          <span>
            <span class="block font-medium">{{ saveError.title }}</span>
            {{ saveError.message }}
          </span>
        </div>
        <footer class="flex gap-2 border-t p-5">
          <DialogClose
            class="flex h-11 flex-1 cursor-pointer items-center justify-center rounded-xl border text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          >
            {{ t('products.form.cancel') }}
          </DialogClose>
          <button
            type="submit"
            form="product-form"
            :disabled="saving"
            :aria-busy="saving || undefined"
            class="flex h-11 flex-[2] cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-wait disabled:opacity-70"
          >
            <FontAwesomeIcon
              :icon="saving ? faSpinner : product ? faFloppyDisk : faBoxesStacked"
              :class="['size-3.5', { 'animate-spin': saving }]"
            />
            {{
              saving
                ? t('products.form.saving')
                : product
                  ? t('products.form.saveChanges')
                  : t('products.form.create')
            }}
          </button>
        </footer>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>
