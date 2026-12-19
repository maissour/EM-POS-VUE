<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'

export interface BreakdownRow {
  key: string
  label: string
  icon?: IconDefinition
  /** Revenue of this row. */
  amount: number
  /** Number of sales. */
  count: number
}

/** Revenue split into rows (payment methods, cashiers...): amount, sales and share bar for each. */
const props = defineProps<{
  title: string
  description: string
  rows: BreakdownRow[]
  /** Amount the shares are computed against; the sum of the rows by default. */
  total?: number
}>()

const { t } = useI18n()
const { money, percent } = useFormat()

const total = computed(() => props.total ?? props.rows.reduce((sum, row) => sum + row.amount, 0))
const share = (row: BreakdownRow) => (total.value ? row.amount / total.value : 0)
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ title }}</CardTitle>
      <CardDescription>{{ description }}</CardDescription>
    </CardHeader>
    <CardContent>
      <ul class="space-y-4">
        <li v-for="row in rows" :key="row.key" class="space-y-1.5">
          <div class="flex items-center justify-between gap-3 text-sm">
            <span class="flex min-w-0 items-center gap-2">
              <span
                v-if="row.icon"
                class="flex size-7 shrink-0 items-center justify-center rounded-md bg-muted text-muted-foreground"
                aria-hidden="true"
              >
                <FontAwesomeIcon :icon="row.icon" class="size-3" />
              </span>
              <span class="truncate font-medium">{{ row.label }}</span>
              <span class="shrink-0 text-xs text-muted-foreground">
                {{ t('sales.list.count', row.count) }}
              </span>
            </span>
            <span class="shrink-0 text-end">
              <span class="font-semibold tabular-nums">{{ money(row.amount) }}</span>
              <span
                class="ms-2 inline-block w-10 text-xs text-muted-foreground tabular-nums"
                dir="ltr"
              >
                {{ percent(share(row)) }}
              </span>
            </span>
          </div>
          <div class="h-1.5 overflow-hidden rounded-full bg-muted" aria-hidden="true">
            <div
              class="h-full rounded-full bg-[#257de0] transition-[width] duration-500"
              :style="{ width: `${share(row) * 100}%` }"
            />
          </div>
        </li>
      </ul>
    </CardContent>
  </Card>
</template>
