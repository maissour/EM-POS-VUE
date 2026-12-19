<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { GridTable, type GridColumn } from 'gridvuejs'

import '@/assets/gridvuejs-theme.css'
import CreditStatusBadge from '@/components/clients/CreditStatusBadge.vue'
import { useFormat } from '@/composables/useFormat'
import type { CreditStatus } from '@/stores/clients'

export interface ClientRow {
  id: number
  name: string
  phone: string
  /** Visits (sales) in the last 30 days. */
  visits: number
  /** Spent in the last 30 days. */
  spent: number
  /** Timestamp of the last sale; 0 = never. */
  lastVisit: number
  balance: number
  creditLimit: number
  status: CreditStatus
}

/**
 * Clients in a gridvuejs table (10 per page, sortable by clicking a header).
 * A click on a row, or on the client's name (keyboard), opens the client.
 */
defineProps<{ rows: ClientRow[]; selectedId: number | null }>()
const emit = defineEmits<{ open: [id: number] }>()

const { t, locale } = useI18n()
const { money, number, daysAgo } = useFormat()

// gridvuejs reads its columns once, when it mounts: the grid is re-created (:key) on a language change.
const columns = computed<GridColumn[]>(() => [
  { field: 'name', title: t('clients.columns.name') },
  { field: 'visits', title: t('clients.columns.visits') },
  { field: 'spent', title: t('clients.columns.spent') },
  { field: 'lastVisit', title: t('clients.columns.lastVisit') },
  { field: 'balance', title: t('clients.columns.balance') },
  { field: 'creditLimit', title: t('clients.columns.creditLimit') },
  { field: 'status', title: t('clients.columns.status') },
])

function onSelectedRows(selected: ClientRow[]): void {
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
      <template #cell-name="{ row }">
        <div class="min-w-48">
          <button
            type="button"
            class="cursor-pointer rounded text-start font-medium outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50"
            :aria-current="row.id === selectedId || undefined"
            @click.stop="emit('open', row.id)"
          >
            {{ row.name }}
          </button>
          <p class="text-xs text-muted-foreground rtl:text-right" dir="ltr">{{ row.phone }}</p>
        </div>
      </template>

      <template #cell-visits="{ row }">
        <span class="tabular-nums">{{ number(row.visits) }}</span>
      </template>

      <template #cell-spent="{ row }">
        <span class="font-medium whitespace-nowrap tabular-nums">{{ money(row.spent) }}</span>
      </template>

      <template #cell-lastVisit="{ row }">
        <span class="whitespace-nowrap text-muted-foreground">
          {{ row.lastVisit ? daysAgo(new Date(row.lastVisit)) : t('clients.never') }}
        </span>
      </template>

      <template #cell-balance="{ row }">
        <span
          class="whitespace-nowrap tabular-nums"
          :class="row.balance > 0 ? 'font-semibold text-red-700' : 'text-muted-foreground'"
        >
          {{ money(row.balance) }}
        </span>
      </template>

      <template #cell-creditLimit="{ row }">
        <span class="whitespace-nowrap text-muted-foreground tabular-nums">
          {{ row.creditLimit ? money(row.creditLimit) : t('clients.noCredit') }}
        </span>
      </template>

      <template #cell-status="{ row }">
        <CreditStatusBadge :status="row.status" />
      </template>
    </GridTable>
  </div>
</template>
