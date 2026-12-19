<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import {
  faCircleCheck,
  faCircleHalfStroke,
  faCircleExclamation,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import type { PaymentStatus } from '@/data/purchases.mock'

/** How much of a purchase is paid: icon + text, so it does not rely on color. */
defineProps<{ status: PaymentStatus }>()

const { t } = useI18n()

const styles = {
  paid: { icon: faCircleCheck, class: 'bg-emerald-50 text-emerald-700' },
  partial: { icon: faCircleHalfStroke, class: 'bg-amber-50 text-amber-800' },
  unpaid: { icon: faCircleExclamation, class: 'bg-red-50 text-red-700' },
} satisfies Record<PaymentStatus, unknown>
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium whitespace-nowrap"
    :class="styles[status].class"
  >
    <FontAwesomeIcon :icon="styles[status].icon" class="size-2.5" />
    {{ t(`purchases.payment.${status}`) }}
  </span>
</template>
