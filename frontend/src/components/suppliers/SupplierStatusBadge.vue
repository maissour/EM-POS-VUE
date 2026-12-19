<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import {
  faCalendarDay,
  faCircleCheck,
  faClock,
  faFileInvoiceDollar,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import type { SupplierStatus } from '@/stores/suppliers'

/** What the shop owes a supplier: icon + text, so it does not rely on color. */
defineProps<{ status: SupplierStatus }>()

const { t } = useI18n()

const styles = {
  clear: { icon: faCircleCheck, class: 'bg-emerald-50 text-emerald-700' },
  owes: { icon: faFileInvoiceDollar, class: 'bg-sky-50 text-sky-700' },
  dueSoon: { icon: faCalendarDay, class: 'bg-amber-50 text-amber-800' },
  overdue: { icon: faClock, class: 'bg-red-50 text-red-700' },
} satisfies Record<SupplierStatus, unknown>
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium whitespace-nowrap"
    :class="styles[status].class"
  >
    <FontAwesomeIcon :icon="styles[status].icon" class="size-2.5" />
    {{ t(`suppliers.status.${status}`) }}
  </span>
</template>
