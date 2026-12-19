<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faCircleCheck, faRotateLeft } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import type { SaleStatus } from '@/data/sales.mock'

/** Status of a sale: icon + text, so it does not rely on color. */
defineProps<{ status: SaleStatus }>()

const { t } = useI18n()

const styles = {
  completed: { icon: faCircleCheck, class: 'bg-emerald-50 text-emerald-700' },
  refunded: { icon: faRotateLeft, class: 'bg-red-50 text-red-700' },
} satisfies Record<SaleStatus, unknown>
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium"
    :class="styles[status].class"
  >
    <FontAwesomeIcon :icon="styles[status].icon" class="size-2.5" />
    {{ t(`sales.status.${status}`) }}
  </span>
</template>
