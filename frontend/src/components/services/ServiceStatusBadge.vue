<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import {
  faBan,
  faCheckDouble,
  faCircleCheck,
  faClock,
  faScrewdriverWrench,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import type { ServiceStatus } from '@/types/service'

/** Status of a repair: icon + text, so it does not rely on color. */
defineProps<{ status: ServiceStatus }>()

const { t } = useI18n()

const styles = {
  waiting: { icon: faClock, class: 'bg-muted text-foreground' },
  inProgress: { icon: faScrewdriverWrench, class: 'bg-sky-50 text-sky-700' },
  ready: { icon: faCircleCheck, class: 'bg-emerald-50 text-emerald-700' },
  delivered: { icon: faCheckDouble, class: 'bg-muted text-muted-foreground' },
  cancelled: { icon: faBan, class: 'bg-red-50 text-red-700' },
} satisfies Record<ServiceStatus, unknown>
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium whitespace-nowrap"
    :class="styles[status].class"
  >
    <FontAwesomeIcon :icon="styles[status].icon" class="size-2.5" />
    {{ t(`repairs.status.${status}`) }}
  </span>
</template>
