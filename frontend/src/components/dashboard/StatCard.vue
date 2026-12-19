<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core'
import { faArrowDown, faArrowUp } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { useFormat } from '@/composables/useFormat'

/** One key figure, with its change compared with a previous period (arrow + sign, not color alone). */
const props = defineProps<{
  label: string
  value: string
  icon: IconDefinition
  /** Today's and yesterday's raw values; omit to hide the comparison. */
  current?: number
  previous?: number
  /** Text after the change; "vs yesterday" by default. */
  comparison?: string
  /** Small text under the value when there is no comparison. */
  note?: string
}>()

const { t } = useI18n()
const { change } = useFormat()

const ratio = computed(() => {
  if (props.current === undefined || !props.previous) return null
  return (props.current - props.previous) / props.previous
})
</script>

<template>
  <div class="flex flex-col gap-3 rounded-xl bg-card p-4 ring-1 ring-foreground/10">
    <div class="flex items-center justify-between gap-2">
      <span class="text-sm text-muted-foreground">{{ label }}</span>
      <span
        class="flex size-8 items-center justify-center rounded-lg bg-muted text-muted-foreground"
        aria-hidden="true"
      >
        <FontAwesomeIcon :icon="icon" class="size-3.5" />
      </span>
    </div>

    <p class="text-2xl font-semibold tracking-tight">{{ value }}</p>

    <p v-if="ratio !== null" class="flex items-center gap-1.5 text-xs text-muted-foreground">
      <span
        class="inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 font-medium"
        :class="ratio >= 0 ? 'bg-emerald-50 text-emerald-700' : 'bg-red-50 text-red-700'"
      >
        <FontAwesomeIcon :icon="ratio >= 0 ? faArrowUp : faArrowDown" class="size-2.5" />
        <span dir="ltr">{{ change(ratio) }}</span>
      </span>
      {{ comparison ?? t('dashboard.vsYesterday') }}
    </p>
    <p v-else-if="note" class="text-xs text-muted-foreground">{{ note }}</p>
  </div>
</template>
