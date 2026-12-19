<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { GridTable, type GridColumn } from 'gridvuejs'

import '@/assets/gridvuejs-theme.css'
import MethodBadge from '@/components/sales/MethodBadge.vue'
import StatusBadge from '@/components/sales/StatusBadge.vue'
import { useFormat } from '@/composables/useFormat'
import type { SaleRecord } from '@/data/sales.mock'

/**
 * Sales in a gridvuejs table (10 per page, sortable by clicking a header).
 * A click on a row, or on its ticket number (keyboard), opens the sale.
 */
const props = defineProps<{ sales: SaleRecord[]; selectedId: number | null }>()
const emit = defineEmits<{ open: [id: number] }>()

const { t, locale } = useI18n()
const { money, number, shortDate, time } = useFormat()

// gridvuejs reads its columns once, when it mounts: the grid is re-created (:key) on a language change.
const columns = computed<GridColumn[]>(() => [
  { field: 'number', title: t('sales.columns.number') },
  { field: 'date', title: t('sales.columns.date') },
  { field: 'client', title: t('sales.columns.client') },
  { field: 'cashier', title: t('sales.columns.cashier') },
  { field: 'method', title: t('sales.columns.method') },
  { field: 'status', title: t('sales.columns.status') },
  { field: 'items', title: t('sales.columns.items') },
  { field: 'total', title: t('sales.columns.total') },
])

// Plain values the grid can sort on (a timestamp for the date, '' for walk-in customers).
const rows = computed(() =>
  props.sales.map((sale) => ({
    id: sale.id,
    number: sale.number,
    date: sale.date.getTime(),
    client: sale.client ?? '',
    cashier: sale.cashier,
    method: sale.method,
    status: sale.status,
    items: sale.items,
    total: sale.total,
  })),
)

type Row = (typeof rows.value)[number]

function onSelectedRows(selected: Row[]): void {
  const row = selected.at(-1)
  if (row) emit('open', row.id)
}
</script>

<template>
  <div class="app-grid">
    <GridTable
      :key="locale"
      :columns="columns"
      :data-items="rows"
      row-id="id"
      @selected-rows="onSelectedRows"
    >
      <template #cell-number="{ row }">
        <button
          type="button"
          class="cursor-pointer rounded font-medium text-[#1c64b8] underline-offset-4 outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('sales.details.open', { number: row.number })"
          :aria-current="row.id === selectedId || undefined"
          dir="ltr"
          @click.stop="emit('open', row.id)"
        >
          {{ row.number }}
        </button>
      </template>

      <template #cell-date="{ row }">
        <span class="whitespace-nowrap">
          {{ shortDate(new Date(row.date)) }}
          <span class="ms-1 text-muted-foreground tabular-nums">{{
            time(new Date(row.date))
          }}</span>
        </span>
      </template>

      <template #cell-client="{ row }">
        <span v-if="row.client" class="whitespace-nowrap">{{ row.client }}</span>
        <span v-else class="whitespace-nowrap text-muted-foreground">{{ t('sales.walkIn') }}</span>
      </template>

      <template #cell-cashier="{ row }">
        <span class="whitespace-nowrap text-muted-foreground">{{ row.cashier }}</span>
      </template>

      <template #cell-method="{ row }">
        <MethodBadge :method="row.method" />
      </template>

      <template #cell-status="{ row }">
        <StatusBadge :status="row.status" />
      </template>

      <template #cell-items="{ row }">
        <span class="tabular-nums">{{ number(row.items) }}</span>
      </template>

      <template #cell-total="{ row }">
        <span
          class="font-semibold whitespace-nowrap tabular-nums"
          :class="row.status === 'refunded' && 'text-muted-foreground line-through'"
        >
          {{ money(row.total) }}
        </span>
      </template>
    </GridTable>
  </div>
</template>
