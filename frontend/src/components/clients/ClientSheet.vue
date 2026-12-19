<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faArrowDown,
  faArrowUp,
  faCircleXmark,
  faFloppyDisk,
  faMoneyBillWave,
  faPhone,
  faSpinner,
  faTriangleExclamation,
  faUserPlus,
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

import CreditStatusBadge from '@/components/clients/CreditStatusBadge.vue'
import MethodBadge from '@/components/sales/MethodBadge.vue'
import { useFormat } from '@/composables/useFormat'
import { describeCommonError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { useClientsStore, type ClientInput, type ClientRecord } from '@/stores/clients'
import { useSalesStore } from '@/stores/sales'

/**
 * Side panel to create a client (client = null) or open one: what they buy, their credit account
 * (balance, history, record a payment) and their details.
 * The details are saved in the backend from here; `saved` tells the page once it is done.
 */
const props = defineProps<{ client: ClientRecord | null }>()
const open = defineModel<boolean>('open', { required: true })
const emit = defineEmits<{
  saved: [client: ClientRecord, created: boolean]
  paid: [id: number, amount: number]
}>()

const { t } = useI18n()
const { money, number, shortDate, longDate, time } = useFormat()
const store = useClientsStore()
const salesStore = useSalesStore()

const account = computed(() => (props.client ? store.accountOf(props.client.id) : null))
const entries = computed(() => (props.client ? store.entriesOf(props.client.id).slice(0, 8) : []))

const initials = computed(() =>
  (props.client?.name ?? '')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0]!.toUpperCase())
    .join(''),
)

// What the client buys (completed sales of the last 90 days, all payment methods).
const sales = computed(() =>
  props.client
    ? salesStore.sales.filter(
        (sale) => sale.clientId === props.client!.id && sale.status === 'completed',
      )
    : [],
)
const last30 = computed(() => {
  const since = Date.now() - 30 * 86_400_000
  return sales.value.filter((sale) => sale.date.getTime() >= since)
})
const spent30 = computed(() => last30.value.reduce((sum, sale) => sum + sale.total, 0))
const average = computed(() =>
  sales.value.length
    ? sales.value.reduce((sum, sale) => sum + sale.total, 0) / sales.value.length
    : 0,
)

// Payment against the balance: an empty field pays it all.
const amount = ref('')
const amountError = ref('')
const toNumber = (value: string) => Number(value.replace(/\s/g, '').replace(',', '.'))

const paying = ref(false)

async function recordPayment(): Promise<void> {
  if (!props.client || !account.value || paying.value) return
  const value = amount.value.trim() === '' ? account.value.balance : toNumber(amount.value)
  if (!Number.isFinite(value) || value <= 0) {
    amountError.value = t('clients.account.amountInvalid')
    return
  }
  if (value > account.value.balance) {
    amountError.value = t('clients.account.amountTooHigh', {
      balance: money(account.value.balance),
    })
    return
  }
  const id = props.client.id
  paying.value = true
  try {
    await store.recordPayment(id, value)
    amount.value = ''
    amountError.value = ''
    emit('paid', id, value)
  } catch (error) {
    const common = describeCommonError(error, t('clients.account.payFailed'))
    if (common) {
      amountError.value = common.message
    } else if (isApiError(error) && (error.status === 400 || error.status === 404)) {
      // What the client owes changed meanwhile (a payment or a refund elsewhere): show it as it is now.
      void store.load(true)
      amountError.value = t('clients.account.changedMeanwhile')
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
  phone: '',
  email: '',
  address: '',
  credit: false,
  creditLimit: '',
  rc: '',
  nif: '',
  nis: '',
  notes: '',
})
const tried = ref(false)

function fill(): void {
  const client = props.client
  form.name = client?.name ?? ''
  form.phone = client?.phone ?? ''
  form.email = client?.email ?? ''
  form.address = client?.address ?? ''
  form.credit = (client?.creditLimit ?? 0) > 0
  form.creditLimit = client?.creditLimit ? String(client.creditLimit) : '10000'
  form.rc = client?.rc ?? ''
  form.nif = client?.nif ?? ''
  form.nis = client?.nis ?? ''
  form.notes = client?.notes ?? ''
  tried.value = false
  clearServerErrors()
  amount.value = ''
  amountError.value = ''
}

// Separate sources: a reload replaces the client object, which must not wipe the form or its errors.
watch(
  [open, () => props.client?.id],
  () => {
    if (open.value) fill()
  },
  { immediate: true },
)

type Field = 'name' | 'phone' | 'email' | 'creditLimit' | 'nif' | 'nis'

const errors = computed(() => {
  const result: Partial<Record<Field, string>> = {}
  if (!form.name.trim()) result.name = t('clients.form.errors.name')
  const digits = form.phone.replace(/[\s.-]/g, '')
  if (!digits) result.phone = t('clients.form.errors.phone')
  else if (!/^0[5-7]\d{8}$/.test(digits) && !/^0[2-4]\d{7}$/.test(digits))
    result.phone = t('clients.form.errors.phoneFormat')
  else {
    const other = store.findByPhone(digits)
    if (other && other.id !== props.client?.id)
      result.phone = t('clients.form.errors.phoneTaken', { name: other.name })
  }
  if (form.email.trim() && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim()))
    result.email = t('clients.form.errors.email')
  if (form.credit) {
    const limit = toNumber(form.creditLimit)
    if (!Number.isFinite(limit) || limit <= 0) result.creditLimit = t('clients.form.errors.limit')
  }
  if (form.nif.trim() && !/^\d{15}$/.test(form.nif.replace(/\s/g, '')))
    result.nif = t('clients.form.errors.nif')
  if (form.nis.trim() && !/^\d{15}$/.test(form.nis.replace(/\s/g, '')))
    result.nis = t('clients.form.errors.nis')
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

// SaveClientRequest properties, as named in ValidationProblemDetails.errors (lower-cased).
const SERVER_FIELDS: Record<string, Field> = {
  name: 'name',
  phone: 'phone',
  email: 'email',
  creditlimit: 'creditLimit',
  taxnumber: 'nif',
  statisticalidentificationnumber: 'nis',
}

async function onSaveFailed(error: unknown): Promise<void> {
  const title = t('clients.form.saveFailedTitle')
  if (isApiError(error) && error.status === 409) {
    // Another client has this phone number (perhaps saved from another till): reload to name them.
    await store.load(true)
    const other = store.findByPhone(form.phone)
    serverErrors.phone =
      other && other.id !== props.client?.id
        ? t('clients.form.errors.phoneTaken', { name: other.name })
        : t('clients.form.errors.phoneTakenOther')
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
    saveError.value = { title, message: t('clients.form.notFound') }
    void store.load(true)
    return
  }
  saveError.value = describeCommonError(error, title) ?? { title, message: t('errors.generic') }
}

const limitBelowBalance = computed(
  () =>
    !!account.value &&
    account.value.balance > 0 &&
    (form.credit ? toNumber(form.creditLimit) : 0) < account.value.balance,
)

async function save(): Promise<void> {
  if (saving.value) return
  tried.value = true
  clearServerErrors()
  if (Object.keys(errors.value).length) return
  const input: ClientInput = {
    name: form.name.trim(),
    phone: form.phone.trim(),
    email: form.email.trim() || null,
    address: form.address.trim() || null,
    creditLimit: form.credit ? toNumber(form.creditLimit) : 0,
    rc: form.rc.trim() || null,
    nif: form.nif.replace(/\s/g, '') || null,
    nis: form.nis.replace(/\s/g, '') || null,
    notes: form.notes.trim() || null,
  }
  const id = props.client?.id ?? null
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
              v-if="client"
              class="flex size-11 shrink-0 items-center justify-center rounded-full bg-gradient-to-br from-cyan-500 to-blue-600 text-sm font-semibold text-white"
              aria-hidden="true"
            >
              {{ initials }}
            </span>
            <div class="min-w-0 space-y-0.5">
              <DialogTitle class="truncate text-lg font-semibold">
                {{ client ? client.name : t('clients.form.newTitle') }}
              </DialogTitle>
              <DialogDescription class="text-sm text-muted-foreground">
                {{
                  client
                    ? t('clients.form.since', { date: longDate(client.createdAt) })
                    : t('clients.form.newDescription')
                }}
              </DialogDescription>
            </div>
          </div>
          <div class="flex shrink-0 items-center gap-1">
            <a
              v-if="client"
              :href="`tel:${client.phone.replace(/\s/g, '')}`"
              class="flex size-8 items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
              :aria-label="t('clients.call', { name: client.name })"
              :title="t('clients.call', { name: client.name })"
            >
              <FontAwesomeIcon :icon="faPhone" class="size-3.5 rtl:-scale-x-100" />
            </a>
            <DialogClose
              class="flex size-8 cursor-pointer items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
              :aria-label="t('clients.form.close')"
            >
              <FontAwesomeIcon :icon="faXmark" class="size-4" />
            </DialogClose>
          </div>
        </header>

        <div class="flex-1 space-y-6 overflow-y-auto p-5">
          <template v-if="client && account">
            <!-- Buying habits -->
            <dl class="grid grid-cols-3 gap-2 text-sm">
              <div class="rounded-lg bg-muted/60 p-3">
                <dt class="text-xs text-muted-foreground">{{ t('clients.columns.spent') }}</dt>
                <dd class="mt-0.5 font-semibold tabular-nums">{{ money(spent30) }}</dd>
              </div>
              <div class="rounded-lg bg-muted/60 p-3">
                <dt class="text-xs text-muted-foreground">{{ t('clients.columns.visits') }}</dt>
                <dd class="mt-0.5 font-semibold tabular-nums">{{ number(last30.length) }}</dd>
              </div>
              <div class="rounded-lg bg-muted/60 p-3">
                <dt class="text-xs text-muted-foreground">{{ t('clients.form.average') }}</dt>
                <dd class="mt-0.5 font-semibold tabular-nums">{{ money(average) }}</dd>
              </div>
            </dl>

            <!-- Credit account -->
            <section class="space-y-3 rounded-xl border p-4">
              <div class="flex items-start justify-between gap-3">
                <div>
                  <h3 class="text-sm font-medium">{{ t('clients.account.title') }}</h3>
                  <p
                    class="text-2xl font-bold tabular-nums"
                    :class="account.balance > 0 ? 'text-red-700' : 'text-emerald-700'"
                  >
                    {{ money(account.balance) }}
                  </p>
                  <p class="text-xs text-muted-foreground">
                    {{
                      client.creditLimit
                        ? t('clients.account.limit', {
                            limit: money(client.creditLimit),
                            available: money(Math.max(0, client.creditLimit - account.balance)),
                          })
                        : t('clients.noCredit')
                    }}
                  </p>
                </div>
                <CreditStatusBadge :status="account.status" />
              </div>

              <form
                v-if="account.balance > 0 || amountError"
                class="space-y-1.5 border-t pt-3"
                novalidate
                @submit.prevent="recordPayment"
              >
                <label for="client-payment" :class="labelClass">
                  {{ t('clients.account.pay') }}
                </label>
                <div class="flex gap-2">
                  <input
                    id="client-payment"
                    v-model="amount"
                    type="text"
                    inputmode="decimal"
                    autocomplete="off"
                    :placeholder="money(account.balance)"
                    :aria-invalid="!!amountError || undefined"
                    aria-describedby="client-payment-help"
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
                    {{ t('clients.account.record') }}
                  </button>
                </div>
                <p
                  id="client-payment-help"
                  class="text-xs"
                  :class="amountError ? 'text-destructive' : 'text-muted-foreground'"
                  :role="amountError ? 'alert' : undefined"
                >
                  {{ amountError || t('clients.account.payHint') }}
                </p>
              </form>

              <div v-if="entries.length" class="border-t pt-3">
                <h4 class="mb-1 text-xs font-medium text-muted-foreground">
                  {{ t('clients.account.history') }}
                </h4>
                <ul class="divide-y text-sm">
                  <li
                    v-for="entry in entries"
                    :key="entry.id"
                    class="flex items-center justify-between gap-3 py-2"
                  >
                    <span class="flex min-w-0 items-center gap-2">
                      <span
                        class="flex size-6 shrink-0 items-center justify-center rounded-full"
                        :class="
                          entry.kind === 'sale'
                            ? 'bg-red-50 text-red-700'
                            : 'bg-emerald-50 text-emerald-700'
                        "
                        aria-hidden="true"
                      >
                        <FontAwesomeIcon
                          :icon="entry.kind === 'sale' ? faArrowUp : faArrowDown"
                          class="size-2.5"
                        />
                      </span>
                      <span class="min-w-0">
                        <span class="block truncate">
                          {{
                            entry.kind === 'sale'
                              ? t('clients.account.creditSale')
                              : t('clients.account.payment')
                          }}
                          <span v-if="entry.reference" class="text-muted-foreground" dir="ltr">
                            {{ entry.reference }}
                          </span>
                        </span>
                        <span class="block text-xs text-muted-foreground">
                          {{ shortDate(entry.date) }} · {{ time(entry.date) }}
                        </span>
                      </span>
                    </span>
                    <span
                      class="shrink-0 font-medium tabular-nums"
                      :class="entry.kind === 'payment' && 'text-emerald-700'"
                      dir="ltr"
                    >
                      {{ entry.kind === 'sale' ? '+' : '−' }}{{ money(entry.amount) }}
                    </span>
                  </li>
                </ul>
              </div>
            </section>

            <!-- Recent purchases -->
            <section v-if="sales.length">
              <h3 class="mb-2 text-sm font-medium">{{ t('clients.form.recent') }}</h3>
              <ul class="divide-y rounded-lg border text-sm">
                <li
                  v-for="sale in sales.slice(-5).reverse()"
                  :key="sale.id"
                  class="flex items-center justify-between gap-3 px-3 py-2"
                >
                  <span class="min-w-0">
                    <span class="block font-medium" dir="ltr">{{ sale.number }}</span>
                    <span class="block text-xs text-muted-foreground">
                      {{ shortDate(sale.date) }} · {{ t('clients.form.items', sale.items) }}
                    </span>
                  </span>
                  <span class="flex shrink-0 items-center gap-2">
                    <MethodBadge :method="sale.method" />
                    <span class="font-medium tabular-nums">{{ money(sale.total) }}</span>
                  </span>
                </li>
              </ul>
            </section>

            <h3 class="border-t pt-5 text-sm font-medium">{{ t('clients.form.details') }}</h3>
          </template>

          <!-- Details -->
          <form id="client-form" class="space-y-4" novalidate @submit.prevent="save">
            <div class="space-y-1.5">
              <label for="client-name" :class="labelClass">{{ t('clients.form.name') }}</label>
              <input
                id="client-name"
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
                <label for="client-phone" :class="labelClass">{{ t('clients.form.phone') }}</label>
                <input
                  id="client-phone"
                  v-model="form.phone"
                  type="tel"
                  autocomplete="off"
                  dir="ltr"
                  placeholder="0550 12 34 56"
                  :class="[fieldClass, 'rtl:text-right']"
                  :aria-invalid="!!show('phone') || undefined"
                />
                <p v-if="show('phone')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('phone') }}
                </p>
              </div>
              <div class="space-y-1.5">
                <label for="client-email" :class="labelClass">
                  {{ t('clients.form.email') }}
                  <span class="font-normal text-muted-foreground">{{
                    t('clients.form.optional')
                  }}</span>
                </label>
                <input
                  id="client-email"
                  v-model="form.email"
                  type="email"
                  autocomplete="off"
                  dir="ltr"
                  placeholder="name@example.com"
                  :class="[fieldClass, 'rtl:text-right']"
                  :aria-invalid="!!show('email') || undefined"
                />
                <p v-if="show('email')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('email') }}
                </p>
              </div>
            </div>

            <div class="space-y-1.5">
              <label for="client-address" :class="labelClass">
                {{ t('clients.form.address') }}
                <span class="font-normal text-muted-foreground">{{
                  t('clients.form.optional')
                }}</span>
              </label>
              <input
                id="client-address"
                v-model="form.address"
                type="text"
                autocomplete="off"
                :class="fieldClass"
              />
            </div>

            <div class="space-y-3 rounded-xl border p-4">
              <label
                class="flex cursor-pointer items-start gap-3 has-focus-visible:rounded-md has-focus-visible:ring-3 has-focus-visible:ring-ring/50"
              >
                <input v-model="form.credit" type="checkbox" class="peer sr-only" />
                <span
                  class="relative mt-0.5 h-5 w-9 shrink-0 rounded-full bg-muted-foreground/30 transition-colors peer-checked:bg-primary after:absolute after:start-0.5 after:top-0.5 after:size-4 after:rounded-full after:bg-white after:shadow-sm after:transition-transform peer-checked:after:translate-x-4 rtl:peer-checked:after:-translate-x-4"
                  aria-hidden="true"
                />
                <span>
                  <span class="block text-sm font-medium">{{ t('clients.form.credit') }}</span>
                  <span class="block text-xs text-muted-foreground">
                    {{ t('clients.form.creditHint') }}
                  </span>
                </span>
              </label>
              <div v-if="form.credit" class="space-y-1.5">
                <label for="client-limit" :class="labelClass">
                  {{ t('clients.columns.creditLimit') }}
                </label>
                <input
                  id="client-limit"
                  v-model="form.creditLimit"
                  type="text"
                  inputmode="decimal"
                  autocomplete="off"
                  :class="[fieldClass, 'tabular-nums']"
                  :aria-invalid="!!show('creditLimit') || undefined"
                />
                <p v-if="show('creditLimit')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('creditLimit') }}
                </p>
              </div>
              <p
                v-if="limitBelowBalance"
                class="rounded-lg bg-amber-50 px-3 py-2 text-xs text-amber-800"
              >
                {{ t('clients.form.limitBelowBalance', { balance: money(account!.balance) }) }}
              </p>
            </div>

            <fieldset class="space-y-3">
              <legend :class="labelClass">
                {{ t('clients.form.business') }}
                <span class="font-normal text-muted-foreground">{{
                  t('clients.form.optional')
                }}</span>
              </legend>
              <p class="-mt-1 text-xs text-muted-foreground">
                {{ t('clients.form.businessHint') }}
              </p>
              <div class="grid gap-4 sm:grid-cols-2">
                <div class="space-y-1.5">
                  <label for="client-nif" class="text-xs font-medium">{{
                    t('clients.form.nif')
                  }}</label>
                  <input
                    id="client-nif"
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
                  <label for="client-nis" class="text-xs font-medium">{{
                    t('clients.form.nis')
                  }}</label>
                  <input
                    id="client-nis"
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
                  <label for="client-rc" class="text-xs font-medium">{{
                    t('clients.form.rc')
                  }}</label>
                  <input
                    id="client-rc"
                    v-model="form.rc"
                    type="text"
                    autocomplete="off"
                    dir="ltr"
                    :class="[fieldClass, 'rtl:text-right']"
                  />
                </div>
              </div>
            </fieldset>

            <div class="space-y-1.5">
              <label for="client-notes" :class="labelClass">
                {{ t('clients.form.notes') }}
                <span class="font-normal text-muted-foreground">{{
                  t('clients.form.optional')
                }}</span>
              </label>
              <textarea
                id="client-notes"
                v-model="form.notes"
                rows="2"
                class="w-full resize-none rounded-lg border bg-background px-3 py-2 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
              />
            </div>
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
            {{ t('clients.form.cancel') }}
          </DialogClose>
          <button
            type="submit"
            form="client-form"
            :disabled="saving"
            :aria-busy="saving || undefined"
            class="flex h-11 flex-[2] cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-wait disabled:opacity-70"
          >
            <FontAwesomeIcon
              :icon="saving ? faSpinner : client ? faFloppyDisk : faUserPlus"
              :class="['size-3.5', { 'animate-spin': saving }]"
            />
            {{
              saving
                ? t('clients.form.saving')
                : client
                  ? t('clients.form.saveChanges')
                  : t('clients.form.create')
            }}
          </button>
        </footer>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>
