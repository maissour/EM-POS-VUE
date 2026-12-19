<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import {
  faCircleCheck,
  faCircleXmark,
  faTriangleExclamation,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import type { StockLevel } from '@/stores/products'

/** Stock level of a product: icon + text, so it does not rely on color. */
defineProps<{ level: StockLevel }>()

const { t } = useI18n()

const styles = {
  ok: { icon: faCircleCheck, class: 'bg-emerald-50 text-emerald-700' },
  low: { icon: faTriangleExclamation, class: 'bg-amber-50 text-amber-800' },
  out: { icon: faCircleXmark, class: 'bg-red-50 text-red-700' },
} satisfies Record<StockLevel, unknown>
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium whitespace-nowrap"
    :class="styles[level].class"
  >
    <FontAwesomeIcon :icon="styles[level].icon" class="size-2.5" />
    {{ t(`products.stock.${level}`) }}
  </span>
</template>
