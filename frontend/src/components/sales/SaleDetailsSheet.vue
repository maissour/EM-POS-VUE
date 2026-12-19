<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
  faRotateLeft,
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

import MethodBadge from '@/components/sales/MethodBadge.vue'
import StatusBadge from '@/components/sales/StatusBadge.vue'
import { useFormat } from '@/composables/useFormat'
import type { SaleRecord } from '@/data/sales.mock'
import { describeCommonError } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { useClientsStore } from '@/stores/clients'
import { useProductsStore } from '@/stores/products'
import { useSalesStore } from '@/stores/sales'

/**
 * Side panel with everything about one sale: products, payment, and the refund action (saved in the
 * backend: the units go back into stock).
 */
const props = defineProps<{ sale: SaleRecord | null }>()
const open = defineModel<boolean>('open', { required: true })

const { t } = useI18n()
const { money, number, longDate, time } = useFormat()
const store = useSalesStore()
const catalog = useProductsStore()
const clients = useClientsStore()

const refunding = ref(false)
const refundError = ref('')

async function refund(id: number): Promise<void> {
  refunding.value = true
  refundError.value = ''
  try {
    await store.refund(id)
  } catch (error) {
    const common = describeCommonError(error, t('sales.details.refundFailed'))
    if (common) refundError.value = common.message
    else if (isApiError(error) && (error.status === 404 || error.status === 409)) {
      // Refunded meanwhile at another till: show it, its stock and the client's account as they are now.
      void store.load(true)
      void catalog.load(true)
      void clients.loadAccounts()
      refundError.value = t('sales.details.changedMeanwhile')
    } else refundError.value = t('errors.generic')
  } finally {
    refunding.value = false
  }
}

const change = computed(() => (props.sale ? props.sale.received - props.sale.total : 0))

// Refund needs a second click within 3 seconds.
const confirming = ref(false)
const { start: startConfirmTimer, stop: stopConfirmTimer } = useTimeoutFn(
  () => (confirming.value = false),
  3000,
  { immediate: false },
)

function onRefund(): void {
  if (!props.sale || refunding.value) return
  if (!confirming.value) {
    confirming.value = true
    startConfirmTimer()
    return
  }
  stopConfirmTimer()
  confirming.value = false
  void refund(props.sale.id)
}

watch(
  // Separate sources: the saved copy of the same sale (after a refund) does not reset the panel.
  [() => props.sale?.id, open],
  () => {
    stopConfirmTimer()
    confirming.value = false
    refundError.value = ''
  },
)
</script>

<template>
  <DialogRoot v-model:open="open">
    <DialogPortal>
      <DialogOverlay
        class="fixed inset-0 z-50 bg-black/30 data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:animate-in data-[state=open]:fade-in-0"
      />
      <DialogContent
        v-if="sale"
        class="fixed inset-y-0 end-0 z-50 flex w-full max-w-md flex-col bg-card shadow-2xl ring-1 ring-foreground/10 duration-300 outline-none data-[state=closed]:animate-out data-[state=closed]:slide-out-to-end data-[state=open]:animate-in data-[state=open]:slide-in-from-end"
      >
        <header class="flex items-start justify-between gap-4 border-b p-5">
          <div class="min-w-0 space-y-1">
            <DialogTitle class="text-lg font-semibold">
              {{ t('sales.details.title') }} <span dir="ltr">{{ sale.number }}</span>
            </DialogTitle>
            <DialogDescription class="text-sm text-muted-foreground">
              {{ longDate(sale.date) }} · <span class="tabular-nums">{{ time(sale.date) }}</span>
            </DialogDescription>
            <div class="flex flex-wrap gap-1.5 pt-1">
              <StatusBadge :status="sale.status" />
              <MethodBadge :method="sale.method" />
            </div>
          </div>
          <DialogClose
            class="flex size-8 shrink-0 cursor-pointer items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
            :aria-label="t('sales.details.close')"
          >
            <FontAwesomeIcon :icon="faXmark" class="size-4" />
          </DialogClose>
        </header>

        <div class="flex-1 space-y-5 overflow-y-auto p-5">
          <dl class="grid grid-cols-2 gap-3 text-sm">
            <div class="rounded-lg bg-muted/60 p-3">
              <dt class="text-xs text-muted-foreground">{{ t('sales.columns.client') }}</dt>
              <dd class="mt-0.5 truncate font-medium">{{ sale.client ?? t('sales.walkIn') }}</dd>
            </div>
            <div class="rounded-lg bg-muted/60 p-3">
              <dt class="text-xs text-muted-foreground">{{ t('sales.columns.cashier') }}</dt>
              <dd class="mt-0.5 truncate font-medium">{{ sale.cashier }}</dd>
            </div>
          </dl>

          <section>
            <h3 class="mb-2 text-sm font-medium">
              {{ t('sales.details.products') }}
              <span class="font-normal text-muted-foreground">
                · {{ t('sales.details.items', sale.items) }}
              </span>
            </h3>
            <ul class="divide-y rounded-lg border">
              <li
                v-for="line in sale.lines"
                :key="line.productId"
                class="flex items-center justify-between gap-3 px-3 py-2.5 text-sm"
              >
                <div class="min-w-0">
                  <p class="truncate font-medium">{{ line.name }}</p>
                  <p class="text-xs text-muted-foreground tabular-nums">
                    {{ number(line.quantity) }} × {{ money(line.price) }}
                  </p>
                </div>
                <span class="shrink-0 font-medium tabular-nums">{{ money(line.total) }}</span>
              </li>
            </ul>
          </section>

          <dl class="space-y-2 rounded-xl bg-muted/60 p-4 text-sm">
            <div class="flex items-center justify-between">
              <dt class="font-medium">{{ t('sales.details.total') }}</dt>
              <dd
                class="text-xl font-bold tabular-nums"
                :class="sale.status === 'refunded' && 'text-muted-foreground line-through'"
              >
                {{ money(sale.total) }}
              </dd>
            </div>
            <template v-if="sale.method === 'cash'">
              <div class="flex justify-between border-t pt-2">
                <dt class="text-muted-foreground">{{ t('sales.details.received') }}</dt>
                <dd class="tabular-nums">{{ money(sale.received) }}</dd>
              </div>
              <div class="flex justify-between">
                <dt class="text-muted-foreground">{{ t('sales.details.change') }}</dt>
                <dd class="tabular-nums">{{ money(change) }}</dd>
              </div>
            </template>
          </dl>
        </div>

        <footer class="space-y-2 border-t p-5">
          <p
            v-if="refundError"
            role="alert"
            class="flex items-start gap-2 rounded-lg border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive"
          >
            <FontAwesomeIcon :icon="faTriangleExclamation" class="mt-0.5 size-3.5 shrink-0" />
            {{ refundError }}
          </p>
          <p
            v-if="sale.status === 'refunded'"
            class="flex items-center justify-center gap-2 rounded-lg bg-red-50 p-3 text-sm font-medium text-red-700"
          >
            <FontAwesomeIcon :icon="faRotateLeft" class="size-3.5" />
            {{ t('sales.details.refunded') }}
          </p>
          <button
            v-else
            type="button"
            :disabled="refunding"
            class="flex h-11 w-full cursor-pointer items-center justify-center gap-2 rounded-xl border text-sm font-semibold outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60"
            :class="
              confirming
                ? 'border-destructive bg-destructive text-white hover:bg-destructive/90'
                : 'border-destructive/40 text-destructive hover:bg-destructive/10'
            "
            @click="onRefund"
          >
            <FontAwesomeIcon
              :icon="refunding ? faSpinner : faRotateLeft"
              class="size-3.5"
              :class="refunding && 'animate-spin'"
            />
            {{
              refunding
                ? t('sales.details.refunding')
                : confirming
                  ? t('sales.details.confirmRefund')
                  : t('sales.details.refund')
            }}
          </button>
        </footer>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>
