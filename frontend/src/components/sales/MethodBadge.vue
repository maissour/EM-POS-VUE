<script setup lang="ts">
import { useI18n } from 'vue-i18n'

import type { PaymentMethod } from '@/types/pos'

/** Payment method of a sale, as a small colored label (text, not color alone). */
defineProps<{ method: PaymentMethod }>()

const { t } = useI18n()

const styles: Record<PaymentMethod, string> = {
  cash: 'bg-muted text-foreground',
  card: 'bg-sky-50 text-sky-700',
  credit: 'bg-amber-50 text-amber-800',
}
</script>

<template>
  <span class="inline-flex rounded-md px-2 py-0.5 text-xs font-medium" :class="styles[method]">
    {{ t(`pos.payment.${method}`) }}
  </span>
</template>
