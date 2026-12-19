<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faBan,
  faCheckDouble,
  faCircleXmark,
  faCreditCard,
  faFloppyDisk,
  faMoneyBillWave,
  faSpinner,
  faTriangleExclamation,
  faUser,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import { useTimeoutFn } from '@vueuse/core'
import {
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogOverlay,
  DialogPortal,
  DialogRoot,
  DialogTitle,
} from 'reka-ui'

import ServiceStatusBadge from '@/components/services/ServiceStatusBadge.vue'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useFormat } from '@/composables/useFormat'
import { describeCommonError, type ErrorMessage } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { useClientsStore } from '@/stores/clients'
import { isOpen, useServicesStore } from '@/stores/services'
import type { OpenServiceStatus, ServiceTicket } from '@/types/service'

/**
 * Side panel to write down a repair (ticket = null) or follow one: move it along (waiting, in progress,
 * ready), hand the device back and take the rest of the price, or cancel it. Everything is saved in the
 * backend from here; `saved` tells the page when a ticket was written or changed.
 */
const props = defineProps<{ ticket: ServiceTicket | null }>()
const open = defineModel<boolean>('open', { required: true })
const emit = defineEmits<{ saved: [ticket: ServiceTicket, created: boolean] }>()

const { t } = useI18n()
const { money, longDate, time } = useFormat()
const store = useServicesStore()
const clients = useClientsStore()
void clients.load()

const editable = computed(() => !props.ticket || isOpen(props.ticket))
const toNumber = (value: string) => Number(value.replace(/\s/g, '').replace(',', '.'))

// ---------- Form ----------

const WALK_IN = 'walk-in'
const form = reactive({
  clientId: WALK_IN,
  name: '',
  phone: '',
  device: '',
  problem: '',
  price: '',
  deposit: '',
  notes: '',
})
const tried = ref(false)

const clientLabel = computed(() =>
  form.clientId === WALK_IN
    ? t('repairs.form.walkIn')
    : (clients.find(Number(form.clientId))?.name ?? props.ticket?.customerName ?? ''),
)

type Field = 'name' | 'phone' | 'device' | 'problem' | 'price' | 'deposit'

const errors = computed(() => {
  const result: Partial<Record<Field, string>> = {}
  if (form.clientId === WALK_IN) {
    if (form.name.trim().length < 2) result.name = t('repairs.form.errors.name')
    const digits = form.phone.replace(/\D/g, '').length
    if (!/^[0-9 .-]*$/.test(form.phone) || digits < 9 || digits > 10)
      result.phone = t('repairs.form.errors.phone')
  }
  if (form.device.trim().length < 2) result.device = t('repairs.form.errors.device')
  if (form.problem.trim().length < 2) result.problem = t('repairs.form.errors.problem')
  const price = form.price.trim() === '' ? 0 : toNumber(form.price)
  const deposit = form.deposit.trim() === '' ? 0 : toNumber(form.deposit)
  if (!Number.isFinite(price) || price < 0) result.price = t('repairs.form.errors.amount')
  if (!Number.isFinite(deposit) || deposit < 0) result.deposit = t('repairs.form.errors.amount')
  else if (price > 0 && deposit > price) result.deposit = t('repairs.form.errors.depositOverPrice')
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

// SaveServiceTicketRequest properties, as named in ValidationProblemDetails.errors (lower-cased).
const SERVER_FIELDS: Record<string, Field> = {
  customername: 'name',
  customerphone: 'phone',
  device: 'device',
  problem: 'problem',
  price: 'price',
  deposit: 'deposit',
}

/** A refusal the form cannot fix by itself: the ticket or the client changed meanwhile. */
function changedMeanwhile(): string {
  void store.load(true)
  void clients.load(true)
  return t('repairs.details.changedMeanwhile')
}

function onSaveFailed(error: unknown): void {
  const title = t('repairs.form.saveFailedTitle')
  if (isApiError(error) && error.status === 400) {
    let mapped = false
    for (const [key, messages] of Object.entries(error.problem?.errors ?? {})) {
      const field = SERVER_FIELDS[key.toLowerCase()]
      if (field && messages[0]) {
        serverErrors[field] = messages[0]
        mapped = true
      }
    }
    if (!mapped) saveError.value = { title, message: error.problem?.detail ?? error.message }
    return
  }
  if (isApiError(error) && (error.status === 404 || error.status === 409)) {
    saveError.value = { title, message: changedMeanwhile() }
    return
  }
  saveError.value = describeCommonError(error, title) ?? { title, message: t('errors.generic') }
}

async function save(): Promise<void> {
  if (saving.value || !editable.value) return
  tried.value = true
  clearServerErrors()
  if (Object.keys(errors.value).length) return
  const walkIn = form.clientId === WALK_IN
  const input = {
    clientId: walkIn ? null : Number(form.clientId),
    customerName: walkIn ? form.name.trim() : null,
    customerPhone: walkIn ? form.phone.trim() : null,
    device: form.device.trim(),
    problem: form.problem.trim(),
    notes: form.notes.trim() || null,
    price: form.price.trim() === '' ? 0 : toNumber(form.price),
    deposit: form.deposit.trim() === '' ? 0 : toNumber(form.deposit),
  }
  const id = props.ticket?.id ?? null
  saving.value = true
  try {
    const saved = id === null ? await store.add(input) : await store.update(id, input)
    emit('saved', saved, id === null)
  } catch (error) {
    onSaveFailed(error)
  } finally {
    saving.value = false
  }
}

// ---------- Actions on an open repair ----------

const busy = ref<'status' | 'deliver' | 'cancel' | null>(null)
const actionError = ref('')

async function act(
  kind: 'status' | 'deliver' | 'cancel',
  run: () => Promise<unknown>,
): Promise<void> {
  if (busy.value) return
  busy.value = kind
  actionError.value = ''
  try {
    await run()
  } catch (error) {
    const common = describeCommonError(error, t('repairs.details.actionFailed'))
    if (common) actionError.value = common.message
    else if (isApiError(error) && (error.status === 404 || error.status === 409))
      actionError.value = changedMeanwhile()
    else if (isApiError(error) && error.status === 400)
      actionError.value = error.problem?.detail ?? error.message
    else actionError.value = t('errors.generic')
  } finally {
    busy.value = null
  }
}

const steps: { value: OpenServiceStatus; label: string }[] = [
  { value: 'waiting', label: 'repairs.status.waiting' },
  { value: 'inProgress', label: 'repairs.status.inProgress' },
  { value: 'ready', label: 'repairs.status.ready' },
]

function moveTo(status: OpenServiceStatus): void {
  const ticket = props.ticket
  if (!ticket || ticket.status === status) return
  void act('status', () => store.setStatus(ticket.id, status))
}

// Pickup: what is left to pay, in cash (empty field = the exact amount) or by card.
const method = ref<'cash' | 'card'>('cash')
const received = ref('')
const due = computed(() => props.ticket?.due ?? 0)
const receivedAmount = computed(() =>
  received.value.trim() === '' ? due.value : toNumber(received.value),
)
const change = computed(() => receivedAmount.value - due.value)
/** A deposit above the price (price not set yet): the price must be written down first. */
const needsPrice = computed(() => !!props.ticket && props.ticket.deposit > props.ticket.price)
const canDeliver = computed(
  () =>
    !!props.ticket &&
    !needsPrice.value &&
    (method.value === 'card' || (Number.isFinite(receivedAmount.value) && change.value >= 0)),
)

function deliver(): void {
  const ticket = props.ticket
  if (!ticket || !canDeliver.value) return
  const value = received.value.trim() === '' ? null : receivedAmount.value
  void act('deliver', () => store.deliver(ticket.id, method.value, value))
}

// Cancelling needs a second click within 3 seconds.
const confirming = ref(false)
const { start: startConfirmTimer, stop: stopConfirmTimer } = useTimeoutFn(
  () => (confirming.value = false),
  3000,
  { immediate: false },
)

function onCancel(): void {
  const ticket = props.ticket
  if (!ticket || busy.value) return
  if (!confirming.value) {
    confirming.value = true
    startConfirmTimer()
    return
  }
  stopConfirmTimer()
  confirming.value = false
  void act('cancel', () => store.cancel(ticket.id))
}

function fill(): void {
  const ticket = props.ticket
  form.clientId = ticket?.clientId ? String(ticket.clientId) : WALK_IN
  form.name = ticket && !ticket.clientId ? ticket.customerName : ''
  form.phone = ticket && !ticket.clientId ? ticket.customerPhone : ''
  form.device = ticket?.device ?? ''
  form.problem = ticket?.problem ?? ''
  form.price = ticket?.price ? String(ticket.price) : ''
  form.deposit = ticket?.deposit ? String(ticket.deposit) : ''
  form.notes = ticket?.notes ?? ''
  tried.value = false
  clearServerErrors()
  method.value = 'cash'
  received.value = ''
  actionError.value = ''
  stopConfirmTimer()
  confirming.value = false
}

// Separate sources: a reload replaces the ticket object, which must not wipe the form or its errors.
watch(
  [open, () => props.ticket?.id],
  () => {
    if (open.value) fill()
  },
  { immediate: true },
)

// After a status change the panel shows the saved ticket: a new price changes what is due.
watch(due, () => (received.value = ''))

const fieldClass =
  'h-10 w-full rounded-lg border bg-background px-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive aria-invalid:ring-destructive/20 disabled:opacity-60'
const areaClass =
  'min-h-20 w-full rounded-lg border bg-background px-3 py-2 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive aria-invalid:ring-destructive/20'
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
            <DialogTitle class="text-lg font-semibold">
              <template v-if="ticket">
                {{ t('repairs.details.title') }} <span dir="ltr">{{ ticket.number }}</span>
              </template>
              <template v-else>{{ t('repairs.form.newTitle') }}</template>
            </DialogTitle>
            <DialogDescription class="text-sm text-muted-foreground">
              <template v-if="ticket">
                {{
                  t('repairs.details.leftOn', {
                    date: longDate(ticket.createdAt),
                    name: ticket.receivedByName,
                  })
                }}
              </template>
              <template v-else>{{ t('repairs.form.newDescription') }}</template>
            </DialogDescription>
            <div v-if="ticket" class="pt-1">
              <ServiceStatusBadge :status="ticket.status" />
            </div>
          </div>
          <DialogClose
            class="flex size-8 shrink-0 cursor-pointer items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
            :aria-label="t('repairs.details.close')"
          >
            <FontAwesomeIcon :icon="faXmark" class="size-4" />
          </DialogClose>
        </header>

        <div class="flex-1 space-y-6 overflow-y-auto p-5">
          <p
            v-if="actionError"
            role="alert"
            class="flex items-start gap-2 rounded-lg border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive"
          >
            <FontAwesomeIcon :icon="faTriangleExclamation" class="mt-0.5 size-3.5 shrink-0" />
            {{ actionError }}
          </p>

          <!-- Progress of an open repair -->
          <section v-if="ticket && editable" class="space-y-2">
            <h3 id="repair-progress" class="text-sm font-medium">
              {{ t('repairs.details.progress') }}
            </h3>
            <div
              role="radiogroup"
              aria-labelledby="repair-progress"
              class="grid grid-cols-3 gap-1 rounded-xl bg-muted p-1"
            >
              <button
                v-for="step in steps"
                :key="step.value"
                type="button"
                role="radio"
                :aria-checked="ticket.status === step.value"
                :disabled="!!busy"
                class="flex h-9 cursor-pointer items-center justify-center gap-1.5 rounded-lg text-xs font-medium outline-none transition-all focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-wait"
                :class="
                  ticket.status === step.value
                    ? 'bg-card text-foreground shadow-sm'
                    : 'text-muted-foreground hover:text-foreground'
                "
                @click="moveTo(step.value)"
              >
                <FontAwesomeIcon
                  v-if="busy === 'status' && ticket.status !== step.value"
                  :icon="faSpinner"
                  class="size-3 animate-spin"
                />
                {{ t(step.label) }}
              </button>
            </div>
          </section>

          <!-- Pickup: hand the device back and take the rest -->
          <section v-if="ticket && editable" class="space-y-3 rounded-xl bg-muted/60 p-4">
            <h3 class="text-sm font-medium">{{ t('repairs.details.pickup') }}</h3>
            <dl class="space-y-1.5 text-sm">
              <div class="flex justify-between">
                <dt class="text-muted-foreground">{{ t('repairs.details.price') }}</dt>
                <dd class="tabular-nums">
                  {{ ticket.price > 0 ? money(ticket.price) : t('repairs.details.notQuoted') }}
                </dd>
              </div>
              <div class="flex justify-between">
                <dt class="text-muted-foreground">{{ t('repairs.details.deposit') }}</dt>
                <dd class="tabular-nums">− {{ money(ticket.deposit) }}</dd>
              </div>
              <div class="flex items-center justify-between border-t pt-2">
                <dt class="font-medium">{{ t('repairs.details.due') }}</dt>
                <dd class="text-xl font-bold tabular-nums">{{ money(due) }}</dd>
              </div>
            </dl>

            <p v-if="needsPrice" class="text-xs text-muted-foreground">
              {{ t('repairs.details.needsPrice') }}
            </p>
            <template v-else>
              <div
                role="radiogroup"
                :aria-label="t('repairs.details.method')"
                class="grid grid-cols-2 gap-2"
              >
                <button
                  v-for="option in [
                    { value: 'cash', icon: faMoneyBillWave, label: 'pos.payment.cash' },
                    { value: 'card', icon: faCreditCard, label: 'pos.payment.card' },
                  ] as const"
                  :key="option.value"
                  type="button"
                  role="radio"
                  :aria-checked="method === option.value"
                  class="flex h-10 cursor-pointer items-center justify-center gap-2 rounded-lg border text-sm font-medium outline-none transition-all focus-visible:ring-3 focus-visible:ring-ring/50"
                  :class="
                    method === option.value
                      ? 'border-primary bg-primary text-primary-foreground shadow-sm'
                      : 'bg-background hover:bg-muted'
                  "
                  @click="method = option.value"
                >
                  <FontAwesomeIcon :icon="option.icon" class="size-3.5" />
                  {{ t(option.label) }}
                </button>
              </div>
              <div v-if="method === 'cash' && due > 0" class="space-y-1.5">
                <label for="repair-received" class="text-xs font-medium text-muted-foreground">
                  {{ t('pos.payment.received') }}
                </label>
                <input
                  id="repair-received"
                  v-model="received"
                  type="text"
                  inputmode="decimal"
                  autocomplete="off"
                  :placeholder="t('pos.payment.receivedPlaceholder')"
                  :class="fieldClass"
                  :aria-invalid="change < 0 || undefined"
                />
                <p
                  class="flex justify-between text-sm"
                  :class="change < 0 ? 'text-destructive' : 'text-muted-foreground'"
                  aria-live="polite"
                >
                  <span>{{ change < 0 ? t('pos.payment.missing') : t('pos.payment.change') }}</span>
                  <span class="font-medium tabular-nums">{{ money(Math.abs(change)) }}</span>
                </p>
              </div>
            </template>

            <button
              type="button"
              :disabled="!canDeliver || !!busy"
              class="flex h-11 w-full cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50"
              @click="deliver"
            >
              <FontAwesomeIcon
                :icon="busy === 'deliver' ? faSpinner : faCheckDouble"
                class="size-3.5"
                :class="busy === 'deliver' && 'animate-spin'"
              />
              {{
                busy === 'deliver'
                  ? t('repairs.details.delivering')
                  : t('repairs.details.deliver', { amount: money(due) })
              }}
            </button>
          </section>

          <!-- A closed repair -->
          <section
            v-if="ticket?.status === 'delivered'"
            class="space-y-1.5 rounded-xl bg-muted/60 p-4 text-sm"
          >
            <p class="flex items-center gap-2 font-medium">
              <FontAwesomeIcon :icon="faCheckDouble" class="size-3.5" />
              {{
                t('repairs.details.deliveredOn', {
                  date: longDate(ticket.deliveredAt!),
                  time: time(ticket.deliveredAt!),
                })
              }}
            </p>
            <dl class="space-y-1.5">
              <div class="flex justify-between">
                <dt class="text-muted-foreground">{{ t('repairs.details.price') }}</dt>
                <dd class="tabular-nums">{{ money(ticket.price) }}</dd>
              </div>
              <div class="flex justify-between">
                <dt class="text-muted-foreground">{{ t('repairs.details.deposit') }}</dt>
                <dd class="tabular-nums">{{ money(ticket.deposit) }}</dd>
              </div>
              <div class="flex justify-between">
                <dt class="text-muted-foreground">
                  {{ t('repairs.details.paidAtPickup') }}
                  <template v-if="ticket.paymentMethod">
                    · {{ t(`pos.payment.${ticket.paymentMethod}`) }}
                  </template>
                </dt>
                <dd class="tabular-nums">{{ money(ticket.paidAtPickup) }}</dd>
              </div>
              <div v-if="ticket.deliveredByName" class="flex justify-between">
                <dt class="text-muted-foreground">{{ t('repairs.details.deliveredBy') }}</dt>
                <dd>{{ ticket.deliveredByName }}</dd>
              </div>
            </dl>
          </section>
          <section
            v-else-if="ticket?.status === 'cancelled'"
            class="space-y-1 rounded-xl bg-red-50 p-4 text-sm text-red-700"
          >
            <p class="flex items-center gap-2 font-medium">
              <FontAwesomeIcon :icon="faBan" class="size-3.5" />
              {{ t('repairs.details.cancelledOn', { date: longDate(ticket.cancelledAt!) }) }}
            </p>
            <p v-if="ticket.deposit > 0">
              {{ t('repairs.details.depositReturned', { amount: money(ticket.deposit) }) }}
            </p>
          </section>

          <!-- Details: written when the device is left, changed while the repair is open -->
          <form id="repair-form" class="space-y-4" novalidate @submit.prevent="save">
            <h3 class="text-sm font-medium">{{ t('repairs.form.details') }}</h3>
            <fieldset :disabled="!editable || saving" class="space-y-4">
              <div class="space-y-1.5">
                <label for="repair-client" :class="labelClass">{{
                  t('repairs.form.customer')
                }}</label>
                <Select v-model="form.clientId" :disabled="!editable || saving">
                  <SelectTrigger id="repair-client" class="h-10! w-full">
                    <FontAwesomeIcon :icon="faUser" class="size-3.5 text-muted-foreground" />
                    <SelectValue class="flex-1 text-start">{{ clientLabel }}</SelectValue>
                  </SelectTrigger>
                  <SelectContent position="popper">
                    <SelectItem :value="WALK_IN">{{ t('repairs.form.walkIn') }}</SelectItem>
                    <SelectItem
                      v-for="client in clients.clients"
                      :key="client.id"
                      :value="String(client.id)"
                    >
                      {{ client.name }}
                    </SelectItem>
                  </SelectContent>
                </Select>
                <p
                  v-if="form.clientId !== WALK_IN && ticket?.clientId === Number(form.clientId)"
                  class="text-xs text-muted-foreground"
                  dir="auto"
                >
                  {{ ticket.customerPhone }}
                </p>
              </div>

              <div v-if="form.clientId === WALK_IN" class="grid gap-4 sm:grid-cols-2">
                <div class="space-y-1.5">
                  <label for="repair-name" :class="labelClass">{{ t('repairs.form.name') }}</label>
                  <input
                    id="repair-name"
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
                <div class="space-y-1.5">
                  <label for="repair-phone" :class="labelClass">{{
                    t('repairs.form.phone')
                  }}</label>
                  <input
                    id="repair-phone"
                    v-model="form.phone"
                    type="tel"
                    dir="ltr"
                    autocomplete="off"
                    placeholder="0550 12 34 56"
                    :class="fieldClass"
                    :aria-invalid="!!show('phone') || undefined"
                  />
                  <p v-if="show('phone')" :class="errorClass">
                    <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('phone') }}
                  </p>
                </div>
              </div>

              <div class="space-y-1.5">
                <label for="repair-device" :class="labelClass">{{
                  t('repairs.form.device')
                }}</label>
                <input
                  id="repair-device"
                  v-model="form.device"
                  type="text"
                  autocomplete="off"
                  :placeholder="t('repairs.form.devicePlaceholder')"
                  :class="fieldClass"
                  :aria-invalid="!!show('device') || undefined"
                />
                <p v-if="show('device')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('device') }}
                </p>
              </div>

              <div class="space-y-1.5">
                <label for="repair-problem" :class="labelClass">{{
                  t('repairs.form.problem')
                }}</label>
                <textarea
                  id="repair-problem"
                  v-model="form.problem"
                  rows="2"
                  :placeholder="t('repairs.form.problemPlaceholder')"
                  :class="areaClass"
                  :aria-invalid="!!show('problem') || undefined"
                />
                <p v-if="show('problem')" :class="errorClass">
                  <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('problem') }}
                </p>
              </div>

              <div class="grid gap-4 sm:grid-cols-2">
                <div class="space-y-1.5">
                  <label for="repair-price" :class="labelClass">{{
                    t('repairs.form.price')
                  }}</label>
                  <input
                    id="repair-price"
                    v-model="form.price"
                    type="text"
                    inputmode="decimal"
                    autocomplete="off"
                    :placeholder="t('repairs.form.pricePlaceholder')"
                    :class="fieldClass"
                    :aria-invalid="!!show('price') || undefined"
                    aria-describedby="repair-price-hint"
                  />
                  <p v-if="show('price')" :class="errorClass">
                    <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('price') }}
                  </p>
                  <p v-else id="repair-price-hint" class="text-xs text-muted-foreground">
                    {{ t('repairs.form.priceHint') }}
                  </p>
                </div>
                <div class="space-y-1.5">
                  <label for="repair-deposit" :class="labelClass">
                    {{ t('repairs.form.deposit') }}
                  </label>
                  <input
                    id="repair-deposit"
                    v-model="form.deposit"
                    type="text"
                    inputmode="decimal"
                    autocomplete="off"
                    placeholder="0"
                    :class="fieldClass"
                    :aria-invalid="!!show('deposit') || undefined"
                  />
                  <p v-if="show('deposit')" :class="errorClass">
                    <FontAwesomeIcon :icon="faCircleXmark" class="size-3" />{{ show('deposit') }}
                  </p>
                </div>
              </div>

              <div class="space-y-1.5">
                <label for="repair-notes" :class="labelClass">{{ t('repairs.form.notes') }}</label>
                <textarea
                  id="repair-notes"
                  v-model="form.notes"
                  rows="2"
                  :placeholder="t('repairs.form.notesPlaceholder')"
                  :class="areaClass"
                />
              </div>
            </fieldset>
          </form>
        </div>

        <footer v-if="editable" class="space-y-2 border-t p-5">
          <div
            v-if="saveError"
            role="alert"
            class="flex items-start gap-2 rounded-lg border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive"
          >
            <FontAwesomeIcon :icon="faTriangleExclamation" class="mt-0.5 size-3.5 shrink-0" />
            <p>
              <span class="font-medium">{{ saveError.title }}</span> {{ saveError.message }}
            </p>
          </div>
          <div class="flex gap-2">
            <button
              v-if="ticket"
              type="button"
              :disabled="!!busy || saving"
              class="flex h-11 cursor-pointer items-center justify-center gap-2 rounded-xl border px-4 text-sm font-semibold outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60"
              :class="
                confirming
                  ? 'border-destructive bg-destructive text-white hover:bg-destructive/90'
                  : 'border-destructive/40 text-destructive hover:bg-destructive/10'
              "
              @click="onCancel"
            >
              <FontAwesomeIcon
                :icon="busy === 'cancel' ? faSpinner : faBan"
                class="size-3.5"
                :class="busy === 'cancel' && 'animate-spin'"
              />
              {{ confirming ? t('repairs.details.confirmCancel') : t('repairs.details.cancel') }}
            </button>
            <button
              type="submit"
              form="repair-form"
              :disabled="saving || !!busy"
              class="flex h-11 flex-1 cursor-pointer items-center justify-center gap-2 rounded-xl text-sm font-semibold outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60"
              :class="
                ticket
                  ? 'border bg-card hover:bg-muted'
                  : 'bg-primary text-primary-foreground hover:bg-primary/90'
              "
            >
              <FontAwesomeIcon
                :icon="saving ? faSpinner : faFloppyDisk"
                class="size-3.5"
                :class="saving && 'animate-spin'"
              />
              {{
                saving
                  ? t('repairs.form.saving')
                  : ticket
                    ? t('repairs.form.save')
                    : t('repairs.form.create')
              }}
            </button>
          </div>
        </footer>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>
