<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faCircleCheck } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import {
  DialogContent,
  DialogDescription,
  DialogOverlay,
  DialogPortal,
  DialogRoot,
  DialogTitle,
} from 'reka-ui'

import { useFormat } from '@/composables/useFormat'
import type { CompletedSale } from '@/types/pos'

/** Shown after Pay: ticket number, amounts and the change to give back. Enter starts the next sale. */
defineProps<{ sale: CompletedSale | null }>()
const open = defineModel<boolean>('open', { required: true })
const emit = defineEmits<{ closed: [] }>()

const { t } = useI18n()
const { money } = useFormat()

/** The parent moves the focus (back to the scan field) instead of the Pay button. */
function onCloseAutoFocus(event: Event): void {
  event.preventDefault()
  emit('closed')
}
</script>

<template>
  <DialogRoot v-model:open="open">
    <DialogPortal>
      <DialogOverlay
        class="fixed inset-0 z-50 bg-black/40 backdrop-blur-[2px] data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:animate-in data-[state=open]:fade-in-0"
      />
      <DialogContent
        v-if="sale"
        class="fixed top-1/2 left-1/2 z-50 w-[calc(100%-2rem)] max-w-sm -translate-x-1/2 -translate-y-1/2 rounded-2xl bg-card p-6 text-center shadow-2xl ring-1 ring-foreground/10 duration-200 outline-none data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=closed]:zoom-out-95 data-[state=open]:animate-in data-[state=open]:fade-in-0 data-[state=open]:zoom-in-95"
        @close-auto-focus="onCloseAutoFocus"
      >
        <span
          class="mx-auto flex size-14 items-center justify-center rounded-full bg-emerald-50 text-emerald-600 duration-500 animate-in zoom-in-50"
          aria-hidden="true"
        >
          <FontAwesomeIcon :icon="faCircleCheck" class="size-7" />
        </span>
        <DialogTitle class="mt-4 text-lg font-semibold">{{ t('pos.done.title') }}</DialogTitle>
        <DialogDescription class="mt-1 text-sm text-muted-foreground">
          <span dir="ltr">{{ sale.ticketNumber }}</span>
          <template v-if="sale.client"> · {{ sale.client }}</template>
        </DialogDescription>

        <dl class="mt-5 space-y-2 rounded-xl bg-muted/60 p-4 text-sm">
          <div class="flex justify-between">
            <dt class="text-muted-foreground">{{ t('pos.done.total') }}</dt>
            <dd class="font-semibold tabular-nums">{{ money(sale.total) }}</dd>
          </div>
          <div class="flex justify-between">
            <dt class="text-muted-foreground">{{ t('pos.done.method') }}</dt>
            <dd class="font-medium">{{ t(`pos.payment.${sale.method}`) }}</dd>
          </div>
          <template v-if="sale.method === 'cash'">
            <div class="flex justify-between">
              <dt class="text-muted-foreground">{{ t('pos.done.received') }}</dt>
              <dd class="tabular-nums">{{ money(sale.received) }}</dd>
            </div>
            <div class="flex items-center justify-between border-t pt-2">
              <dt class="font-medium">{{ t('pos.done.change') }}</dt>
              <dd class="text-2xl font-bold text-emerald-700 tabular-nums">
                {{ money(sale.change) }}
              </dd>
            </div>
          </template>
        </dl>

        <button
          type="button"
          class="mt-5 flex h-12 w-full cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="open = false"
        >
          {{ t('pos.done.newSale') }}
          <kbd class="rounded-md bg-primary-foreground/15 px-1.5 py-0.5 font-mono text-[0.7rem]">
            Enter
          </kbd>
        </button>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>
