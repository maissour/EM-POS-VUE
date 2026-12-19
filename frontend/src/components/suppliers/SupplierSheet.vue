<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import {
  faCartPlus,
  faCheck,
  faCircleXmark,
  faClock,
  faSpinner,
  faTriangleExclamation,
  faFloppyDisk,
  faList,
  faMoneyBillWave,
  faPhone,
  faPlus,
  faTruckFast,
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
import SupplierStatusBadge from '@/components/suppliers/SupplierStatusBadge.vue'
import { useFormat } from '@/composables/useFormat'
import type { ProductCategory } from '@/data/pos.mock'
import { describeCommonError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { stockLevel, useProductsStore } from '@/stores/products'
import { usePurchasesStore } from '@/stores/purchases'
import { useSuppliersStore, type SupplierInput, type SupplierRecord } from '@/stores/suppliers'

/**
 * Side panel to create a supplier (supplier = null) or open one: what the shop owes them (pay the
 * oldest invoices first), deliveries on the way, their products running low, and their details.
 * The details are saved in the backend from here; `saved` tells the page once it is done.
 */
const props = defineProps<{ supplier: SupplierRecord | null }>()
const open = defineModel<boolean>('open', { required: true })
const emit = defineEmits<{
  saved: [supplier: SupplierRecord, created: boolean]
  paid: [id: number, amount: number]
}>()

const { t } = useI18n()
const { money, number, shortDate, longDate, daysAgo } = useFormat()
const store = useSuppliersStore()
const purchasesStore = usePurchasesStore()
const catalog = useProductsStore()

const CATEGORIES: ProductCategory[] = ['grocery', 'drinks', 'dairy', 'bakery', 'snacks', 'hygiene']
const TERMS = [0, 7, 15, 30, 45, 60]

const account = computed(() => (props.supplier ? store.accountOf(props.supplier.id) : null))

const purchases = computed(() =>
  props.supplier
    ? purchasesStore.purchases.filter((purchase) => purchase.supplierId === props.supplier!.id)
    : [],
)
const received30 = computed(() => {
  const since = Date.now() - 30 * 86_400_000
  return purchases.value.filter(
    (purchase) => purchase.status === 'received' && purchase.receivedAt!.getTime() >= since,
  )
})
const bought30 = computed(() => received30.value.reduce((sum, purchase) => sum + purchase.total, 0))
const lastDelivery = computed(() =>
  purchases.value
    .filter((purchase) => purchase.status === 'received')
    .reduce<Date | null>(
      (last, purchase) => (!last || purchase.receivedAt! > last ? purchase.receivedAt! : last),
      null,
    ),
)
const onTheWay = computed(() =>
  purchases.value
    .filter((purchase) => purchase.status === 'ordered')
    .sort((a, b) => (a.expectedAt?.getTime() ?? 0) - (b.expectedAt?.getTime() ?? 0)),
)

// Products this supplier delivers (by category) that are low or out of stock.
const lowProducts = computed(() =>
  props.supplier
    ? catalog.activeProducts
        .filter(
          (product) =>
            props.supplier!.categories.includes(product.category) && stockLevel(product) !== 'ok',
        )
        .sort((a, b) => a.stock / a.minStock - b.stock / b.minStock)
    : [],
)

const initials = computed(() =>
  (props.supplier?.name ?? '')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0]!.toUpperCase())
    .join(''),
)

// Payment: an empty field pays the whole balance; it settles the oldest invoices first.
const amount = ref('')
const amountError = ref('')
const toNumber = (value: string) => Number(value.replace(/\s/g, '').replace(',', '.'))

const paying = ref(false)

async function recordPayment(): Promise<void> {
  if (!props.supplier || !account.value || paying.value) return
  const value = amount.value.trim() === '' ? account.value.balance : toNumber(amount.value)
  if (!Number.isFinite(value) || value <= 0) {
    amountError.value = t('suppliers.account.amountInvalid')
    return
  }
  if (value > account.value.balance) {
    amountError.value = t('suppliers.account.amountTooHigh', {
      balance: money(account.value.balance),
    })
    return
  }
  const id = props.supplier.id
  paying.value = true
  try {
    await store.pay(id, value)
    amount.value = ''
    amountError.value = ''
    emit('paid', id, value)
  } catch (error) {
    const common = describeCommonError(error, t('suppliers.account.payFailed'))
    if (common) {
      amountError.value = common.message
    } else if (isApiError(error) && [400, 404, 409].includes(error.status)) {
      // What is owed changed meanwhile (a payment or a delivery elsewhere): show it as it is now.
      void purchasesStore.load(true)
      amountError.value = t('suppliers.account.changedMeanwhile')
    } else {
      amountError.value = t('errors.generic')
    }
  } finally {
    paying.value = false
  }
}
watch(amount, () => (amountError.value = ''))

// Details form.
const form = reactive({
  name: '',
  contact: '',
  phone: '',
  email: '',
  address: '',
  categories: [] as ProductCategory[],
  paymentTermDays: 30,
  every: '7',
  nif: '',
  nis: '',
  rc: '',
  notes: '',
  active: true,
})
const tried = ref(false)

function fill(): void {
  const supplier = props.supplier
  form.name = supplier?.name ?? ''
  form.contact = supplier?.contact ?? ''
  form.phone = supplier?.phone ?? ''
  form.email = supplier?.email ?? ''
  form.address = supplier?.address ?? ''
  form.categories = [...(supplier?.categories ?? [])]
  form.paymentTermDays = supplier?.paymentTermDays ?? 30
  form.every = String(supplier?.every ?? 7)
  form.nif = supplier?.nif ?? ''
  form.nis = supplier?.nis ?? ''
  form.rc = supplier?.rc ?? ''
  form.notes = supplier?.notes ?? ''
  form.active = supplier?.active ?? true
  tried.value = false
  clearServerErrors()
  amount.value = ''
  amountError.value = ''
}

watch(
  [open, () => props.supplier?.id],
  () => {
    if (open.value) fill()
  },
  { immediate: true },
)

function toggleCategory(category: ProductCategory): void {
  const index = form.categories.indexOf(category)
  if (index >= 0) form.categories.splice(index, 1)
  else form.categories.push(category)
}

type Field = 'name' | 'phone' | 'email' | 'categories' | 'every' | 'nif' | 'nis'

const errors = computed(() => {
  const result: Partial<Record<Field, string>> = {}
  if (!form.name.trim()) result.name = t('suppliers.form.errors.name')
  const digits = form.phone.replace(/[\s.-]/g, '')
  if (!digits) result.phone = t('suppliers.form.errors.phone')
  else if (!/^0[5-7]\d{8}$/.test(digits) && !/^0[2-4]\d{7}$/.test(digits))
    result.phone = t('suppliers.form.errors.phoneFormat')
  else {
    const other = store.findByPhone(digits)
    if (other && other.id !== props.supplier?.id)
      result.phone = t('suppliers.form.errors.phoneTaken', { name: other.name })
  }
  if (form.email.trim() && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim()))
    result.email = t('suppliers.form.errors.email')
  if (!form.categories.length) result.categories = t('suppliers.form.errors.categories')
  const every = Number(form.every)
  if (!Number.isInteger(every) || every < 1 || every > 90)
    result.every = t('suppliers.form.errors.every')
  if (form.nif.trim() && !/^\d{15}$/.test(form.nif.replace(/\s/g, '')))
    result.nif = t('suppliers.form.errors.nif')
  if (form.nis.trim() && !/^\d{15}$/.test(form.nis.replace(/\s/g, '')))
    result.nis = t('suppliers.form.errors.nis')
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
  () => ({ ...form, categories: [...form.categories] }),
  (now, before) => {
    for (const field of Object.keys(serverErrors) as Field[]) {
      if (JSON.stringify(now[field]) !== JSON.stringify(before[field])) delete serverErrors[field]
    }
  },
)

const show = (field: Field) =>
  serverErrors[field] ?? (tried.value ? errors.value[field] : undefined)

// SaveSupplierRequest properties, as named in ValidationProblemDetails.errors (lower-cased).
const SERVER_FIELDS: Record<string, Field> = {
  name: 'name',
  phone: 'phone',
  email: 'email',
  categories: 'categories',
  deliveryeverydays: 'every',
  taxnumber: 'nif',
  statisticalidentificationnumber: 'nis',
}

async function onSaveFailed(error: unknown): Promise<void> {
  const title = t('suppliers.form.saveFailedTitle')
  if (isApiError(error) && error.status === 409) {
    // Another supplier has this phone number (perhaps saved from another till): reload to name it.
    await store.load(true)
    const other = store.findByPhone(form.phone)
    serverErrors.phone =
      other && other.id !== props.supplier?.id
        ? t('suppliers.form.errors.phoneTaken', { name: other.name })
        : t('suppliers.form.errors.phoneTakenOther')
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
    saveError.value = { title, message: t('suppliers.form.notFound') }
    void store.load(true)
    return
  }
  saveError.value = describeCommonError(error, title) ?? { title, message: t('errors.generic') }
}

async function save(): Promise<void> {
  if (saving.value) return
  tried.value = true
  clearServerErrors()
  if (Object.keys(errors.value).length) return
  const input: SupplierInput = {
    name: form.name.trim(),
    contact: form.contact.trim() || null,
    phone: form.phone.trim(),
    email: form.email.trim() || null,
    address: form.address.trim() || null,
    categories: CATEGORIES.filter((category) => form.categories.includes(category)),
    paymentTermDays: form.paymentTermDays,
    every: Number(form.every),
    nif: form.nif.replace(/\s/g, '') || null,
    nis: form.nis.replace(/\s/g, '') || null,
    rc: form.rc.trim() || null,
    notes: form.notes.trim() || null,
    active: form.active,
  }
  const id = props.supplier?.id ?? null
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

const fieldClass =
  'h-10 w-full rounded-lg border bg-background px-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive aria-invalid:ring-destructive/20'
const labelClass = 'text-sm font-medium'
const errorClass = 'flex items-center gap-1.5 text-xs text-destructive'
const chipClass =
  'flex cursor-pointer items-center gap-1.5 rounded-lg border px-3 py-1.5 text-sm outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50'
const actionClass =
  'flex h-9 flex-1 items-center justify-center gap-2 rounded-lg border text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50'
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
          <div class="flex min-w-0 items-center gap-3">
            <span
              v-if="supplier"
              class="flex size-11 shrink-0 items-center justify-center rounded-xl bg-gradient-to-br from-teal-500 to-emerald-600 text-sm font-semibold text-white"
              aria-hidden="true"
            >
              {{ initials }}
            </span>
            <div class="min-w-0 space-y-0.5">
              <DialogTitle class="truncate text-lg font-semibold">
                {{ supplier ? supplier.name : t('suppliers.form.newTitle') }}
              </DialogTitle>
              <DialogDescription class="text-sm text-muted-foreground">
                {{
                  supplier
                    ? t('suppliers.form.since', { date: longDate(supplier.createdAt) })
                    : t('suppliers.form.newDescription')
                }}
              </DialogDescription>
            </div>
          </div>
          <div class="flex shrink-0 items-center gap-1">
            <a
              v-if="supplier"
              :href="`tel:${supplier.phone.replace(/\s/g, '')}`"
              class="flex size-8 items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
              :aria-label="t('suppliers.call', { name: supplier.name })"
              :title="t('suppliers.call', { name: supplier.name })"
            >
              <FontAwesomeIcon :icon="faPhone" class="size-3.5 rtl:-scale-x-100" />
            </a>
            <DialogClose
              class="flex size-8 cursor-pointer items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
              :aria-label="t('suppliers.form.close')"
            >
              <FontAwesomeIcon :icon="faXmark" class="size-4" />
            </DialogClose>
          </div>
        </header>

        <div class="flex-1 space-y-6 overflow-y-auto p-5">
          <template v-if="supplier && account">
            <p
              v-if="!supplier.active"
              class="rounded-lg bg-muted px-3 py-2 text-sm text-muted-foreground"
            >
              {{ t('suppliers.form.inactiveNotice') }}
            </p>

            <!-- Shortcuts -->
            <div class="flex gap-2">
              <RouterLink
                v-if="supplier.active"
                :to="{ name: 'purchase-new', query: { supplier: supplier.id } }"
                :class="actionClass"
              >
                <FontAwesomeIcon :icon="faCartPlus" class="size-3.5" />
                {{ t('suppliers.form.newPurchase') }}
              </RouterLink>
              <RouterLink
                :to="{ name: 'purchases', query: { supplier: supplier.name } }"
                :class="actionClass"
              >
                <FontAwesomeIcon :icon="faList" class="size-3.5" />
                {{ t('suppliers.form.allPurchases') }}
              </RouterLink>
            </div>

            <!-- Activity -->
            <dl class="grid grid-cols-3 gap-2 text-sm">
              <div class="rounded-lg bg-muted/60 p-3">
                <dt class="text-xs text-muted-foreground">{{ t('suppliers.columns.bought') }}</dt>
                <dd class="mt-0.5 font-semibold tabular-nums">{{ money(bought30) }}</dd>
              </div>
              <div class="rounded-lg bg-muted/60 p-3">
                <dt class="text-xs text-muted-foreground">{{ t('suppliers.form.deliveries') }}</dt>
                <dd class="mt-0.5 font-semibold tabular-nums">{{ number(received30.length) }}</dd>
              </div>
              <div class="rounded-lg bg-muted/60 p-3">
                <dt class="text-xs text-muted-foreground">
                  {{ t('suppliers.columns.lastDelivery') }}
                </dt>
                <dd class="mt-0.5 font-semibold">
                  {{ lastDelivery ? daysAgo(lastDelivery) : t('suppliers.never') }}
                </dd>
              </div>
            </dl>

            <!-- What the shop owes -->
            <section class="space-y-3 rounded-xl border p-4">
              <div class="flex items-start justify-between gap-3">
                <div>
                  <h3 class="text-sm font-medium">{{ t('suppliers.account.title') }}</h3>
                  <p
                    class="text-2xl font-bold tabular-nums"
                    :class="account.balance > 0 ? 'text-foreground' : 'text-emerald-700'"
                  >
                    {{ money(account.balance) }}
                  </p>
                  <p class="text-xs text-muted-foreground">
                    {{
                      supplier.paymentTermDays
                        ? t('suppliers.term', supplier.paymentTermDays)
                        : t('suppliers.onDelivery')
                    }}
                    <span v-if="account.overdue" class="font-medium text-red-700">
                      · {{ t('suppliers.overdueShort', { amount: money(account.overdue) }) }}
                    </span>
                  </p>
                </div>
                <SupplierStatusBadge :status="account.status" />
              </div>

              <form
                v-if="account.balance > 0"
                class="space-y-1.5 border-t pt-3"
                novalidate
                @submit.prevent="recordPayment"
              >
                <label for="supplier-payment" :class="labelClass">
                  {{ t('suppliers.account.pay') }}
                </label>
                <div class="flex gap-2">
                  <input
                    id="supplier-payment"
                    v-model="amount"
                    type="text"
                    inputmode="decimal"
                    autocomplete="off"
                    :placeholder="money(account.balance)"
                    :aria-invalid="!!amountError || undefined"
                    aria-describedby="supplier-payment-help"
                    :class="[fieldClass, 'tabular-nums']"
                  />
                  <button
                    type="submit"
                    :disabled="paying"
                    class="flex h-10 shrink-0 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60"
                  >
                    <FontAwesomeIcon
                      :icon="paying ? faSpinner : faMoneyBillWave"
                      class="size-3.5"
                      :class="paying && 'animate-spin'"
                    />
                    {{ t('suppliers.account.record') }}
                  </button>
                </div>
                <p
                  id="supplier-payment-help"
                  class="text-xs"
                  :class="amountError ? 'text-destructive' : 'text-muted-foreground'"
                  :role="amountError ? 'alert' : undefined"
                >
                  {{ amountError || t('suppliers.account.payHint') }}
                </p>
              </form>

              <div v-if="account.invoices.length" class="border-t pt-3">
                <h4 class="mb-1 text-xs font-medium text-muted-foreground">
                  {{ t('suppliers.account.invoices', account.invoices.length) }}
                </h4>
                <ul class="divide-y text-sm">
                  <li v-for="invoice in account.invoices" :key="invoice.purchase.id">
                    <RouterLink
                      :to="{ name: 'purchases', query: { open: invoice.purchase.id } }"
                      class="-mx-2 flex items-center justify-between gap-3 rounded-md px-2 py-2 outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
                    >
                      <span class="min-w-0">
                        <span class="block font-medium" dir="ltr">
                          {{ invoice.purchase.number }}
                        </span>
                        <span class="block text-xs text-muted-foreground">
                          {{
                            t('suppliers.account.received', {
                              date: shortDate(invoice.purchase.receivedAt!),
                            })
                          }}
                          ·
                          <span
                            v-if="invoice.overdue"
                            class="inline-flex items-center gap-1 font-medium text-red-700"
                          >
                            <FontAwesomeIcon :icon="faClock" class="size-2.5" />
                            {{ t('suppliers.due.late', { when: daysAgo(invoice.due) }) }}
                          </span>
                          <span v-else>
                            {{ t('suppliers.due.when', { when: daysAgo(invoice.due) }) }}
                          </span>
                        </span>
                      </span>
                      <span class="shrink-0 text-end">
                        <span class="block font-medium tabular-nums">
                          {{ money(invoice.balance) }}
                        </span>
                        <span
                          v-if="invoice.purchase.paid > 0"
                          class="block text-xs text-muted-foreground tabular-nums"
                        >
                          {{ t('suppliers.account.of', { total: money(invoice.purchase.total) }) }}
                        </span>
                      </span>
                    </RouterLink>
                  </li>
                </ul>
              </div>
            </section>

            <!-- Deliveries on the way -->
            <section v-if="onTheWay.length">
              <h3 class="mb-2 text-sm font-medium">{{ t('suppliers.form.onTheWay') }}</h3>
              <ul class="divide-y rounded-lg border text-sm">
                <li v-for="purchase in onTheWay" :key="purchase.id">
                  <RouterLink
                    :to="{ name: 'purchases', query: { open: purchase.id } }"
                    class="flex items-center justify-between gap-3 px-3 py-2 outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
                  >
                    <span class="flex min-w-0 items-center gap-2">
                      <FontAwesomeIcon
                        :icon="faTruckFast"
                        class="size-3.5 text-muted-foreground rtl:-scale-x-100"
                      />
                      <span class="min-w-0">
                        <span class="block font-medium" dir="ltr">{{ purchase.number }}</span>
                        <span class="block text-xs text-muted-foreground">
                          {{
                            purchase.expectedAt
                              ? t('suppliers.form.expected', { when: daysAgo(purchase.expectedAt) })
                              : ''
                          }}
                        </span>
                      </span>
                    </span>
                    <span class="shrink-0 font-medium tabular-nums">
                      {{ money(purchase.total) }}
                    </span>
                  </RouterLink>
                </li>
              </ul>
            </section>

            <!-- Products running low -->
            <section>
              <div class="mb-2 flex items-center justify-between gap-3">
                <h3 class="text-sm font-medium">{{ t('suppliers.form.lowStock') }}</h3>
                <RouterLink
                  v-if="lowProducts.length && supplier.active"
                  :to="{ name: 'purchase-new', query: { supplier: supplier.id, restock: 1 } }"
                  class="flex h-8 items-center gap-1.5 rounded-lg bg-primary px-3 text-xs font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
                >
                  <FontAwesomeIcon :icon="faCartPlus" class="size-3" />
                  {{ t('suppliers.form.orderThese') }}
                </RouterLink>
              </div>
              <p
                v-if="!lowProducts.length"
                class="rounded-lg border border-dashed p-4 text-center text-sm text-muted-foreground"
              >
                {{ t('suppliers.form.stockOk') }}
              </p>
              <ul v-else class="divide-y rounded-lg border text-sm">
                <li
                  v-for="product in lowProducts"
                  :key="product.id"
                  class="flex items-center justify-between gap-3 px-3 py-2"
                >
                  <span class="min-w-0">
                    <span class="block truncate font-medium">{{ product.name }}</span>
                    <span class="block text-xs text-muted-foreground tabular-nums">
                      {{
                        t('suppliers.form.stockLine', {
                          stock: number(product.stock),
                          min: number(product.minStock),
                        })
                      }}
                    </span>
                  </span>
                  <StockBadge :level="stockLevel(product)" />
                </li>
              </ul>
            </section>

            <h3 class="border-t pt-5 text-sm font-medium">{{ t('suppliers.form.details') }}</h3>
          </template>

          <!-- Details -->
          <form id="supplier-form" class="space-y-4" novalidate @submit.prevent="save">
            <div class="space-y-1.5">
              <label for="supplier-name" :class="labelClass">{{ t('suppliers.form.name') }}</label>
              <input
                id="supplier-name"
                v-model="form.name"
                type="text"
                autocomplete="off"
                :class="fieldClass"
                :aria-invalid="!!show('name') || undefined"
              />
              <p v-if="show('name')" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('name') }}
              </p>
            </div>

            <div class="grid gap-4 sm:grid-cols-2">
              <div class="space-y-1.5">
                <label for="supplier-contact" :class="labelClass">
                  {{ t('suppliers.form.contact') }}
                  <span class="font-normal text-muted-foreground">{{
                    t('suppliers.form.optional')
                  }}</span>
                </label>
                <input
                  id="supplier-contact"
                  v-model="form.contact"
                  type="text"
                  autocomplete="off"
                  :class="fieldClass"
                />
              </div>
              <div class="space-y-1.5">
                <label for="supplier-phone" :class="labelClass">
                  {{ t('suppliers.form.phone') }}
                </label>
                <input
                  id="supplier-phone"
                  v-model="form.phone"
                  type="tel"
                  autocomplete="off"
                  dir="ltr"
                  placeholder="021 45 12 30"
                  :class="[fieldClass, 'rtl:text-right']"
                  :aria-invalid="!!show('phone') || undefined"
                />
                <p v-if="show('phone')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('phone') }}
                </p>
              </div>
            </div>

            <div class="grid gap-4 sm:grid-cols-2">
              <div class="space-y-1.5">
                <label for="supplier-email" :class="labelClass">
                  {{ t('suppliers.form.email') }}
                  <span class="font-normal text-muted-foreground">{{
                    t('suppliers.form.optional')
                  }}</span>
                </label>
                <input
                  id="supplier-email"
                  v-model="form.email"
                  type="email"
                  autocomplete="off"
                  dir="ltr"
                  placeholder="orders@example.com"
                  :class="[fieldClass, 'rtl:text-right']"
                  :aria-invalid="!!show('email') || undefined"
                />
                <p v-if="show('email')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('email') }}
                </p>
              </div>
              <div class="space-y-1.5">
                <label for="supplier-address" :class="labelClass">
                  {{ t('suppliers.form.address') }}
                  <span class="font-normal text-muted-foreground">{{
                    t('suppliers.form.optional')
                  }}</span>
                </label>
                <input
                  id="supplier-address"
                  v-model="form.address"
                  type="text"
                  autocomplete="off"
                  :class="fieldClass"
                />
              </div>
            </div>

            <fieldset class="space-y-1.5">
              <legend :class="labelClass">{{ t('suppliers.form.categories') }}</legend>
              <p class="text-xs text-muted-foreground">{{ t('suppliers.form.categoriesHint') }}</p>
              <div class="flex flex-wrap gap-2 pt-1">
                <button
                  v-for="category in CATEGORIES"
                  :key="category"
                  type="button"
                  :aria-pressed="form.categories.includes(category)"
                  :class="[
                    chipClass,
                    form.categories.includes(category)
                      ? 'border-primary bg-primary/10 font-medium text-primary'
                      : 'bg-background hover:bg-muted',
                  ]"
                  @click="toggleCategory(category)"
                >
                  <FontAwesomeIcon
                    v-if="form.categories.includes(category)"
                    :icon="faCheck"
                    class="size-2.5"
                  />
                  {{ t(`products.categories.${category}`) }}
                </button>
              </div>
              <p v-if="show('categories')" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('categories') }}
              </p>
            </fieldset>

            <fieldset class="space-y-1.5">
              <legend :class="labelClass">{{ t('suppliers.form.paymentTerm') }}</legend>
              <div class="flex flex-wrap gap-2 pt-1">
                <button
                  v-for="term in TERMS"
                  :key="term"
                  type="button"
                  :aria-pressed="form.paymentTermDays === term"
                  :class="[
                    chipClass,
                    form.paymentTermDays === term
                      ? 'border-primary bg-primary/10 font-medium text-primary'
                      : 'bg-background hover:bg-muted',
                  ]"
                  @click="form.paymentTermDays = term"
                >
                  {{ term ? t('suppliers.form.days', term) : t('suppliers.onDelivery') }}
                </button>
              </div>
            </fieldset>

            <div class="space-y-1.5">
              <label for="supplier-every" :class="labelClass">
                {{ t('suppliers.form.every') }}
              </label>
              <div class="flex items-center gap-2">
                <input
                  id="supplier-every"
                  v-model="form.every"
                  type="number"
                  min="1"
                  max="90"
                  inputmode="numeric"
                  :class="[fieldClass, 'w-24 tabular-nums']"
                  :aria-invalid="!!show('every') || undefined"
                />
                <span class="text-sm text-muted-foreground">{{
                  t('suppliers.form.daysUnit')
                }}</span>
              </div>
              <p v-if="show('every')" :class="errorClass">
                <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('every') }}
              </p>
            </div>

            <div class="grid gap-4 sm:grid-cols-2">
              <div class="space-y-1.5">
                <label for="supplier-nif" :class="labelClass">
                  {{ t('suppliers.form.nif') }}
                  <span class="font-normal text-muted-foreground">{{
                    t('suppliers.form.optional')
                  }}</span>
                </label>
                <input
                  id="supplier-nif"
                  v-model="form.nif"
                  type="text"
                  inputmode="numeric"
                  autocomplete="off"
                  dir="ltr"
                  :class="[fieldClass, 'tabular-nums rtl:text-right']"
                  :aria-invalid="!!show('nif') || undefined"
                />
                <p v-if="show('nif')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('nif') }}
                </p>
              </div>
              <div class="space-y-1.5">
                <label for="supplier-nis" :class="labelClass">
                  {{ t('suppliers.form.nis') }}
                  <span class="font-normal text-muted-foreground">{{
                    t('suppliers.form.optional')
                  }}</span>
                </label>
                <input
                  id="supplier-nis"
                  v-model="form.nis"
                  type="text"
                  inputmode="numeric"
                  autocomplete="off"
                  dir="ltr"
                  :class="[fieldClass, 'tabular-nums rtl:text-right']"
                  :aria-invalid="!!show('nis') || undefined"
                />
                <p v-if="show('nis')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('nis') }}
                </p>
              </div>
              <div class="space-y-1.5">
                <label for="supplier-rc" :class="labelClass">
                  {{ t('suppliers.form.rc') }}
                  <span class="font-normal text-muted-foreground">{{
                    t('suppliers.form.optional')
                  }}</span>
                </label>
                <input
                  id="supplier-rc"
                  v-model="form.rc"
                  type="text"
                  autocomplete="off"
                  dir="ltr"
                  :class="[fieldClass, 'rtl:text-right']"
                />
              </div>
            </div>

            <div class="space-y-1.5">
              <label for="supplier-notes" :class="labelClass">
                {{ t('suppliers.form.notes') }}
                <span class="font-normal text-muted-foreground">{{
                  t('suppliers.form.optional')
                }}</span>
              </label>
              <textarea
                id="supplier-notes"
                v-model="form.notes"
                rows="2"
                class="w-full resize-none rounded-lg border bg-background px-3 py-2 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
              />
            </div>

            <label
              class="flex cursor-pointer items-start gap-3 rounded-xl border p-4 has-focus-visible:ring-3 has-focus-visible:ring-ring/50"
            >
              <input v-model="form.active" type="checkbox" class="peer sr-only" />
              <span
                class="relative mt-0.5 h-5 w-9 shrink-0 rounded-full bg-muted-foreground/30 transition-colors peer-checked:bg-primary after:absolute after:start-0.5 after:top-0.5 after:size-4 after:rounded-full after:bg-white after:shadow-sm after:transition-transform peer-checked:after:translate-x-4 rtl:peer-checked:after:-translate-x-4"
                aria-hidden="true"
              />
              <span>
                <span class="block text-sm font-medium">{{ t('suppliers.form.active') }}</span>
                <span class="block text-xs text-muted-foreground">
                  {{ t('suppliers.form.activeHint') }}
                </span>
              </span>
            </label>
          </form>
        </div>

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
            {{ t('suppliers.form.cancel') }}
          </DialogClose>
          <button
            type="submit"
            form="supplier-form"
            :disabled="saving"
            :aria-busy="saving || undefined"
            class="flex h-11 flex-[2] cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-wait disabled:opacity-70"
          >
            <FontAwesomeIcon
              :icon="saving ? faSpinner : supplier ? faFloppyDisk : faPlus"
              :class="['size-3.5', { 'animate-spin': saving }]"
            />
            {{
              saving
                ? t('suppliers.form.saving')
                : supplier
                  ? t('suppliers.form.saveChanges')
                  : t('suppliers.form.create')
            }}
          </button>
        </footer>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>
