<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faBan, faCircleCheck, faTruckFast } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import type { PurchaseStatus } from '@/data/purchases.mock'

/** Delivery status of a purchase: icon + text, so it does not rely on color. */
defineProps<{ status: PurchaseStatus }>()

const { t } = useI18n()

const styles = {
  ordered: { icon: faTruckFast, class: 'bg-sky-50 text-sky-700' },
  received: { icon: faCircleCheck, class: 'bg-emerald-50 text-emerald-700' },
  cancelled: { icon: faBan, class: 'bg-muted text-muted-foreground' },
} satisfies Record<PurchaseStatus, unknown>
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium whitespace-nowrap"
    :class="styles[status].class"
  >
    <FontAwesomeIcon :icon="styles[status].icon" class="size-2.5" />
    {{ t(`purchases.status.${status}`) }}
  </span>
</template>
