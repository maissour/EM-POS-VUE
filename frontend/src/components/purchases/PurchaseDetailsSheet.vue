<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faBan,
  faBoxesPacking,
  faCircleCheck,
  faMoneyBillWave,
  faSpinner,
  faTriangleExclamation,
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

import PaymentStatusBadge from '@/components/purchases/PaymentStatusBadge.vue'
import PurchaseStatusBadge from '@/components/purchases/PurchaseStatusBadge.vue'
import { useFormat } from '@/composables/useFormat'
import { paymentStatus, type Purchase } from '@/data/purchases.mock'
import { describeCommonError } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { usePurchasesStore } from '@/stores/purchases'
import { useSuppliersStore } from '@/stores/suppliers'

/**
 * Side panel with everything about one purchase: supplier, products and costs, payments.
 * Actions, saved in the backend: receive the goods of an order (they go into stock), cancel an order,
 * record a payment to the supplier.
 */
const props = defineProps<{ purchase: Purchase | null }>()
const open = defineModel<boolean>('open', { required: true })

const { t } = useI18n()
const { money, number, longDate, shortDate, daysAgo } = useFormat()
const store = usePurchasesStore()

// One action at a time; its failure shows above the buttons.
type Action = 'receive' | 'cancel' | 'pay'
const busy = ref<Action | null>(null)
const actionError = ref('')

function describe(error: unknown): string {
  const common = describeCommonError(error, t('purchases.details.actionFailed'))
  if (common) return common.message
  // 400 / 404 / 409: the purchase changed meanwhile (paid, received or cancelled elsewhere).
  if (isApiError(error) && [400, 404, 409].includes(error.status)) {
    void store.load(true)
    return t('purchases.details.changedMeanwhile')
  }
  return t('errors.generic')
}

async function run(kind: Action, action: () => Promise<unknown>): Promise<boolean> {
  if (busy.value) return false
  busy.value = kind
  actionError.value = ''
  try {
    await action()
    return true
  } catch (error) {
    actionError.value = describe(error)
    return false
  } finally {
    busy.value = null
  }
}

function receive(): void {
  if (!props.purchase) return
  const id = props.purchase.id
  void run('receive', () => store.receive(id))
}

const suppliers = useSuppliersStore()
const supplier = computed(() =>
  props.purchase ? suppliers.find(props.purchase.supplierId) : undefined,
)
const balance = computed(() =>
  props.purchase && props.purchase.status !== 'cancelled'
    ? props.purchase.total - props.purchase.paid
    : 0,
)
const isOverdue = computed(
  () =>
    balance.value > 0 &&
    !!props.purchase?.dueDate &&
    props.purchase.dueDate.getTime() < new Date().setHours(0, 0, 0, 0),
)

// Payment: an empty field pays the whole balance.
const amount = ref('')
const amountError = ref('')

const amountValue = computed(() =>
  amount.value.trim() === ''
    ? balance.value
    : Number(amount.value.replace(/\s/g, '').replace(',', '.')),
)

async function recordPayment(): Promise<void> {
  if (!props.purchase) return
  const value = amountValue.value
  if (!Number.isFinite(value) || value <= 0) {
    amountError.value = t('purchases.details.amountInvalid')
    return
  }
  if (value > balance.value) {
    amountError.value = t('purchases.details.amountTooHigh', { balance: money(balance.value) })
    return
  }
  const id = props.purchase.id
  if (await run('pay', () => store.pay(id, value))) {
    amount.value = ''
    amountError.value = ''
  }
}

// Cancelling an order needs a second click within 3 seconds.
const confirmingCancel = ref(false)
const { start: startCancelTimer, stop: stopCancelTimer } = useTimeoutFn(
  () => (confirmingCancel.value = false),
  3000,
  { immediate: false },
)

function onCancel(): void {
  if (!props.purchase) return
  if (!confirmingCancel.value) {
    confirmingCancel.value = true
    startCancelTimer()
    return
  }
  stopCancelTimer()
  confirmingCancel.value = false
  const id = props.purchase.id
  void run('cancel', () => store.cancel(id))
}

watch(
  // Separate sources: a saved copy of the same purchase (after an action) does not reset the panel.
  [() => props.purchase?.id, open],
  () => {
    stopCancelTimer()
    confirmingCancel.value = false
    amount.value = ''
    amountError.value = ''
    actionError.value = ''
  },
)
watch(amount, () => (amountError.value = ''))

const secondaryButton =
  'flex h-11 w-full cursor-pointer items-center justify-center gap-2 rounded-xl border text-sm font-semibold outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50'
</script>

<template>
  <DialogRoot v-model:open="open">
    <DialogPortal>
      <DialogOverlay
        class="fixed inset-0 z-50 bg-black/30 data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:animate-in data-[state=open]:fade-in-0"
      />
      <DialogContent
        v-if="purchase"
        class="fixed inset-y-0 end-0 z-50 flex w-full max-w-md flex-col bg-card shadow-2xl ring-1 ring-foreground/10 duration-300 outline-none data-[state=closed]:animate-out data-[state=closed]:slide-out-to-end data-[state=open]:animate-in data-[state=open]:slide-in-from-end"
      >
        <header class="flex items-start justify-between gap-4 border-b p-5">
          <div class="min-w-0 space-y-1">
            <DialogTitle class="text-lg font-semibold">
              {{ t('purchases.details.title') }} <span dir="ltr">{{ purchase.number }}</span>
            </DialogTitle>
            <DialogDescription class="truncate text-sm text-muted-foreground">
              {{ purchase.supplierName }} · {{ longDate(purchase.date) }}
            </DialogDescription>
            <div class="flex flex-wrap gap-1.5 pt-1">
              <PurchaseStatusBadge :status="purchase.status" />
              <PaymentStatusBadge
                v-if="purchase.status !== 'cancelled'"
                :status="paymentStatus(purchase)"
              />
            </div>
          </div>
          <DialogClose
            class="flex size-8 shrink-0 cursor-pointer items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
            :aria-label="t('purchases.details.close')"
          >
            <FontAwesomeIcon :icon="faXmark" class="size-4" />
          </DialogClose>
        </header>

        <div class="flex-1 space-y-5 overflow-y-auto p-5">
          <dl class="grid grid-cols-2 gap-3 text-sm">
            <div class="col-span-2 rounded-lg bg-muted/60 p-3">
              <dt class="text-xs text-muted-foreground">{{ t('purchases.columns.supplier') }}</dt>
              <dd class="mt-0.5 font-medium">{{ purchase.supplierName }}</dd>
              <dd v-if="supplier" class="text-xs text-muted-foreground">
                <span dir="ltr">{{ supplier.phone }}</span> ·
                {{
                  supplier.paymentTermDays
                    ? t('purchases.details.term', supplier.paymentTermDays)
                    : t('purchases.details.cashOnDelivery')
                }}
              </dd>
            </div>
            <div class="rounded-lg bg-muted/60 p-3">
              <dt class="text-xs text-muted-foreground">{{ t('purchases.columns.reference') }}</dt>
              <dd class="mt-0.5 truncate font-medium" dir="ltr">{{ purchase.reference ?? '—' }}</dd>
            </div>
            <div class="rounded-lg bg-muted/60 p-3">
              <template v-if="purchase.status === 'received' && purchase.receivedAt">
                <dt class="text-xs text-muted-foreground">
                  {{ t('purchases.details.receivedOn') }}
                </dt>
                <dd class="mt-0.5 font-medium">{{ shortDate(purchase.receivedAt) }}</dd>
              </template>
              <template v-else-if="purchase.status === 'ordered' && purchase.expectedAt">
                <dt class="text-xs text-muted-foreground">
                  {{ t('purchases.details.expectedOn') }}
                </dt>
                <dd class="mt-0.5 font-medium">{{ daysAgo(purchase.expectedAt) }}</dd>
              </template>
              <template v-else>
                <dt class="text-xs text-muted-foreground">
                  {{ t('purchases.details.orderedOn') }}
                </dt>
                <dd class="mt-0.5 font-medium">{{ shortDate(purchase.date) }}</dd>
              </template>
            </div>
          </dl>

          <section>
            <h3 class="mb-2 text-sm font-medium">
              {{ t('purchases.details.products') }}
              <span class="font-normal text-muted-foreground">
                · {{ t('purchases.details.units', purchase.items) }}
              </span>
            </h3>
            <ul class="divide-y rounded-lg border">
              <li
                v-for="line in purchase.lines"
                :key="line.productId"
                class="flex items-center justify-between gap-3 px-3 py-2.5 text-sm"
              >
                <div class="min-w-0">
                  <p class="truncate font-medium">{{ line.name }}</p>
                  <p class="text-xs text-muted-foreground tabular-nums">
                    {{ number(line.quantity) }} × {{ money(line.cost) }}
                  </p>
                </div>
                <span class="shrink-0 font-medium tabular-nums">{{ money(line.total) }}</span>
              </li>
            </ul>
          </section>

          <dl class="space-y-2 rounded-xl bg-muted/60 p-4 text-sm">
            <div class="flex items-center justify-between">
              <dt class="font-medium">{{ t('purchases.details.total') }}</dt>
              <dd
                class="text-xl font-bold tabular-nums"
                :class="purchase.status === 'cancelled' && 'text-muted-foreground line-through'"
              >
                {{ money(purchase.total) }}
              </dd>
            </div>
            <template v-if="purchase.status !== 'cancelled'">
              <div class="flex justify-between border-t pt-2">
                <dt class="text-muted-foreground">{{ t('purchases.details.paid') }}</dt>
                <dd class="tabular-nums">{{ money(purchase.paid) }}</dd>
              </div>
              <div class="flex items-center justify-between">
                <dt class="font-medium">{{ t('purchases.details.balance') }}</dt>
                <dd
                  class="font-semibold tabular-nums"
                  :class="balance > 0 ? 'text-red-700' : 'text-emerald-700'"
                >
                  {{ money(balance) }}
                </dd>
              </div>
              <p
                v-if="balance > 0 && purchase.dueDate"
                class="text-xs"
                :class="isOverdue ? 'font-medium text-red-700' : 'text-muted-foreground'"
              >
                {{
                  isOverdue
                    ? t('purchases.details.overdueSince', { date: shortDate(purchase.dueDate) })
                    : t('purchases.details.dueOn', { date: shortDate(purchase.dueDate) })
                }}
              </p>
            </template>
          </dl>

          <!-- Payment to the supplier -->
          <form
            v-if="balance > 0"
            class="space-y-2 rounded-xl border p-4"
            novalidate
            @submit.prevent="recordPayment"
          >
            <label for="purchase-payment" class="text-sm font-medium">
              {{ t('purchases.details.payAmount') }}
            </label>
            <div class="flex gap-2">
              <input
                id="purchase-payment"
                v-model="amount"
                type="text"
                inputmode="decimal"
                autocomplete="off"
                :placeholder="money(balance)"
                :aria-invalid="!!amountError || undefined"
                aria-describedby="purchase-payment-help"
                class="h-10 min-w-0 flex-1 rounded-lg border bg-background px-3 text-sm tabular-nums outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive"
              />
              <button
                type="submit"
                :disabled="!!busy"
                class="flex h-10 shrink-0 cursor-pointer items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60"
              >
                <FontAwesomeIcon
                  :icon="busy === 'pay' ? faSpinner : faMoneyBillWave"
                  class="size-3.5"
                  :class="busy === 'pay' && 'animate-spin'"
                />
                {{ t('purchases.details.recordPayment') }}
              </button>
            </div>
            <p
              id="purchase-payment-help"
              class="text-xs"
              :class="amountError ? 'text-destructive' : 'text-muted-foreground'"
              :role="amountError ? 'alert' : undefined"
            >
              {{ amountError || t('purchases.details.payHint') }}
            </p>
          </form>
        </div>

        <footer class="space-y-2 border-t p-5">
          <p
            v-if="actionError"
            role="alert"
            class="flex items-start gap-2 rounded-lg border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive"
          >
            <FontAwesomeIcon :icon="faTriangleExclamation" class="mt-0.5 size-3.5 shrink-0" />
            {{ actionError }}
          </p>
          <template v-if="purchase.status === 'ordered'">
            <button
              type="button"
              :disabled="!!busy"
              class="flex h-11 w-full cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60"
              @click="receive"
            >
              <FontAwesomeIcon
                :icon="busy === 'receive' ? faSpinner : faBoxesPacking"
                class="size-3.5"
                :class="busy === 'receive' && 'animate-spin'"
              />
              {{
                busy === 'receive'
                  ? t('purchases.details.receiving')
                  : t('purchases.details.receive')
              }}
            </button>
            <button
              v-if="purchase.paid === 0"
              type="button"
              :disabled="!!busy"
              :class="[
                secondaryButton,
                confirmingCancel
                  ? 'border-destructive bg-destructive text-white hover:bg-destructive/90'
                  : 'border-destructive/40 text-destructive hover:bg-destructive/10',
                'disabled:cursor-not-allowed disabled:opacity-60',
              ]"
              @click="onCancel"
            >
              <FontAwesomeIcon :icon="faBan" class="size-3.5" />
              {{
                confirmingCancel
                  ? t('purchases.details.confirmCancel')
                  : t('purchases.details.cancel')
              }}
            </button>
          </template>
          <p
            v-else-if="purchase.status === 'cancelled'"
            class="flex items-center justify-center gap-2 rounded-lg bg-muted p-3 text-sm font-medium text-muted-foreground"
          >
            <FontAwesomeIcon :icon="faBan" class="size-3.5" />
            {{ t('purchases.details.cancelled') }}
          </p>
          <p
            v-else-if="balance === 0"
            class="flex items-center justify-center gap-2 rounded-lg bg-emerald-50 p-3 text-sm font-medium text-emerald-700"
          >
            <FontAwesomeIcon :icon="faCircleCheck" class="size-3.5" />
            {{ t('purchases.details.settled') }}
          </p>
          <p v-else class="text-center text-xs text-muted-foreground">
            {{ t('purchases.details.receivedNote') }}
          </p>
        </footer>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>
