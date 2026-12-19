<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faCreditCard,
  faHandHoldingDollar,
  faMoneyBillWave,
  faTrashCan,
  faUser,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { useFormat } from '@/composables/useFormat'
import type { Client } from '@/data/pos.mock'
import type { PaymentMethod } from '@/types/pos'

/**
 * Right side of the till: client, totals, payment method, cash received and change, then Pay.
 * An empty "received" field means the exact amount was given.
 */
const props = defineProps<{
  ticketNumber: string
  total: number
  itemCount: number
  lineCount: number
  clients: Client[]
  /** The sale is being saved: Pay waits. */
  saving?: boolean
}>()
const emit = defineEmits<{ pay: []; clear: [] }>()

const clientId = defineModel<string>('clientId', { required: true })
const method = defineModel<PaymentMethod>('method', { required: true })
const received = defineModel<string>('received', { required: true })

const { t } = useI18n()
const { money, number } = useFormat()

const WALK_IN = 'walk-in'
const isWalkIn = computed(() => clientId.value === WALK_IN)

// Rendered here (not left to the Select) so it follows a language change.
const clientLabel = computed(() =>
  isWalkIn.value
    ? t('pos.payment.walkIn')
    : (props.clients.find((client) => String(client.id) === clientId.value)?.name ?? ''),
)

const receivedAmount = computed(() => {
  const value = Number(received.value.replace(',', '.'))
  return received.value.trim() === '' || !Number.isFinite(value) ? props.total : value
})
const change = computed(() => receivedAmount.value - props.total)

/** Exact amount plus the next round amounts a customer usually hands over. */
const suggestions = computed(() => {
  const total = props.total
  if (total <= 0) return []
  const rounded = [100, 500, 1000, 2000, 5000].map((step) => Math.ceil(total / step) * step)
  return [...new Set(rounded.filter((value) => value > total))].slice(0, 3)
})

const canPay = computed(() => {
  if (props.lineCount === 0 || props.saving) return false
  if (method.value === 'cash') return change.value >= 0
  if (method.value === 'credit') return !isWalkIn.value
  return true
})

// Credit needs a known client: fall back to cash if the client is cleared.
watch(isWalkIn, (walkIn) => {
  if (walkIn && method.value === 'credit') method.value = 'cash'
})

const methods = [
  { value: 'cash', label: 'pos.payment.cash', icon: faMoneyBillWave },
  { value: 'card', label: 'pos.payment.card', icon: faCreditCard },
  { value: 'credit', label: 'pos.payment.credit', icon: faHandHoldingDollar },
] as const

/** Clearing a sale needs a second click within 3 seconds. */
const confirmingClear = ref(false)
let confirmTimer: ReturnType<typeof setTimeout> | undefined

function onClear(): void {
  if (confirmingClear.value) {
    clearTimeout(confirmTimer)
    confirmingClear.value = false
    emit('clear')
    return
  }
  confirmingClear.value = true
  confirmTimer = setTimeout(() => (confirmingClear.value = false), 3000)
}
</script>

<template>
  <aside
    :aria-label="t('pos.payment.title')"
    class="flex flex-col gap-5 rounded-xl bg-card p-5 ring-1 ring-foreground/10"
  >
    <!-- Header -->
    <div class="flex items-center justify-between gap-3">
      <h2 class="font-semibold">{{ t('pos.payment.title') }}</h2>
      <span
        class="rounded-md bg-muted px-2 py-0.5 font-mono text-xs text-muted-foreground"
        dir="ltr"
      >
        {{ ticketNumber }}
      </span>
    </div>

    <!-- Client -->
    <div class="space-y-1.5">
      <label for="pos-client" class="text-xs font-medium text-muted-foreground">
        {{ t('pos.payment.client') }}
      </label>
      <Select v-model="clientId">
        <SelectTrigger id="pos-client" class="h-10! w-full">
          <FontAwesomeIcon :icon="faUser" class="size-3.5 text-muted-foreground" />
          <SelectValue class="flex-1 text-start">{{ clientLabel }}</SelectValue>
        </SelectTrigger>
        <SelectContent position="popper">
          <SelectItem :value="WALK_IN">{{ t('pos.payment.walkIn') }}</SelectItem>
          <SelectItem v-for="client in clients" :key="client.id" :value="String(client.id)">
            {{ client.name }}
          </SelectItem>
        </SelectContent>
      </Select>
    </div>

    <!-- Totals -->
    <div class="space-y-2 rounded-xl bg-muted/60 p-4">
      <div class="flex justify-between text-sm text-muted-foreground">
        <span>{{ t('pos.payment.items') }}</span>
        <span class="tabular-nums">{{ number(itemCount) }}</span>
      </div>
      <div class="flex justify-between text-sm text-muted-foreground">
        <span>{{ t('pos.payment.lines') }}</span>
        <span class="tabular-nums">{{ number(lineCount) }}</span>
      </div>
      <div class="border-t pt-3">
        <p class="text-sm text-muted-foreground">{{ t('pos.payment.total') }}</p>
        <p
          :key="total"
          class="mt-1 text-4xl font-bold tracking-tight duration-200 animate-in fade-in"
          aria-live="polite"
        >
          {{ money(total) }}
        </p>
      </div>
    </div>

    <!-- Payment method -->
    <div class="space-y-1.5">
      <p id="pos-method-label" class="text-xs font-medium text-muted-foreground">
        {{ t('pos.payment.method') }}
      </p>
      <div role="radiogroup" aria-labelledby="pos-method-label" class="grid grid-cols-3 gap-2">
        <button
          v-for="option in methods"
          :key="option.value"
          type="button"
          role="radio"
          :aria-checked="method === option.value"
          :disabled="option.value === 'credit' && isWalkIn"
          class="flex cursor-pointer flex-col items-center gap-1.5 rounded-xl border px-2 py-3 text-xs font-medium outline-none transition-all focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-40"
          :class="
            method === option.value
              ? 'border-primary bg-primary text-primary-foreground shadow-sm'
              : 'bg-background hover:bg-muted'
          "
          @click="method = option.value"
        >
          <FontAwesomeIcon :icon="option.icon" class="size-4" />
          {{ t(option.label) }}
        </button>
      </div>
      <p v-if="isWalkIn" class="text-xs text-muted-foreground">
        {{ t('pos.payment.creditNeedsClient') }}
      </p>
    </div>

    <!-- Cash received and change -->
    <div v-if="method === 'cash'" class="space-y-2">
      <label for="pos-received" class="text-xs font-medium text-muted-foreground">
        {{ t('pos.payment.received') }}
      </label>
      <input
        id="pos-received"
        v-model="received"
        type="text"
        inputmode="decimal"
        autocomplete="off"
        :placeholder="t('pos.payment.receivedPlaceholder')"
        class="h-11 w-full rounded-lg border bg-background px-3 text-lg font-semibold tabular-nums outline-none placeholder:text-sm placeholder:font-normal focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
      />
      <div v-if="suggestions.length" class="flex flex-wrap gap-1.5">
        <button
          type="button"
          class="cursor-pointer rounded-lg border bg-background px-2.5 py-1 text-xs font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="received = ''"
        >
          {{ t('pos.payment.exact') }}
        </button>
        <button
          v-for="amount in suggestions"
          :key="amount"
          type="button"
          class="cursor-pointer rounded-lg border bg-background px-2.5 py-1 text-xs font-medium tabular-nums outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="received = String(amount)"
        >
          {{ money(amount) }}
        </button>
      </div>
      <div
        class="flex items-center justify-between rounded-lg px-3 py-2 text-sm font-medium"
        :class="change >= 0 ? 'bg-emerald-50 text-emerald-800' : 'bg-red-50 text-red-700'"
        aria-live="polite"
      >
        <span>{{ change >= 0 ? t('pos.payment.change') : t('pos.payment.missing') }}</span>
        <span class="text-base font-bold tabular-nums">{{ money(Math.abs(change)) }}</span>
      </div>
    </div>

    <!-- Actions -->
    <div class="mt-auto grid grid-cols-[auto_1fr] gap-2">
      <button
        type="button"
        class="flex h-14 cursor-pointer items-center justify-center gap-2 rounded-xl border px-4 text-sm font-medium outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50"
        :class="
          confirmingClear
            ? 'border-destructive bg-destructive/10 text-destructive'
            : 'bg-background text-muted-foreground hover:bg-destructive/10 hover:text-destructive'
        "
        :disabled="lineCount === 0"
        :title="t('pos.payment.clear')"
        @click="onClear"
      >
        <FontAwesomeIcon :icon="faTrashCan" class="size-4" />
        <span :class="confirmingClear ? '' : 'sr-only'">
          {{ confirmingClear ? t('pos.payment.confirmClear') : t('pos.payment.clear') }}
        </span>
      </button>
      <button
        type="button"
        class="flex h-14 cursor-pointer items-center justify-center gap-3 rounded-xl bg-primary px-4 text-base font-semibold text-primary-foreground shadow-sm outline-none transition-all hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50 active:translate-y-px disabled:cursor-not-allowed disabled:opacity-40"
        :disabled="!canPay"
        :aria-busy="saving || undefined"
        @click="emit('pay')"
      >
        {{ saving ? t('pos.payment.saving') : t('pos.payment.pay') }}
        <span class="tabular-nums">{{ money(total) }}</span>
        <kbd
          class="rounded-md bg-primary-foreground/15 px-1.5 py-0.5 font-mono text-[0.7rem]"
          dir="ltr"
        >
          F9
        </kbd>
      </button>
    </div>
  </aside>
</template>
