<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import {
  faCircleCheck,
  faCircleExclamation,
  faClock,
  faHandHoldingDollar,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import type { CreditStatus } from '@/stores/clients'

/** State of a client's credit account: icon + text, so it does not rely on color. */
defineProps<{ status: CreditStatus }>()

const { t } = useI18n()

const styles = {
  clear: { icon: faCircleCheck, class: 'bg-emerald-50 text-emerald-700' },
  owes: { icon: faHandHoldingDollar, class: 'bg-sky-50 text-sky-700' },
  overdue: { icon: faClock, class: 'bg-amber-50 text-amber-800' },
  overLimit: { icon: faCircleExclamation, class: 'bg-red-50 text-red-700' },
} satisfies Record<CreditStatus, unknown>
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium whitespace-nowrap"
    :class="styles[status].class"
  >
    <FontAwesomeIcon :icon="styles[status].icon" class="size-2.5" />
    {{ t(`clients.status.${status}`) }}
  </span>
</template>
