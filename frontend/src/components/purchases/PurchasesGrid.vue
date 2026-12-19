<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { GridTable, type GridColumn } from 'gridvuejs'

import '@/assets/gridvuejs-theme.css'
import PaymentStatusBadge from '@/components/purchases/PaymentStatusBadge.vue'
import PurchaseStatusBadge from '@/components/purchases/PurchaseStatusBadge.vue'
import { useFormat } from '@/composables/useFormat'
import { paymentStatus, type Purchase } from '@/data/purchases.mock'

/**
 * Purchases in a gridvuejs table (10 per page, sortable by clicking a header).
 * A click on a row, or on its number (keyboard), opens the purchase.
 */
const props = defineProps<{ purchases: Purchase[]; selectedId: number | null }>()
const emit = defineEmits<{ open: [id: number] }>()

const { t, locale } = useI18n()
const { money, number, shortDate } = useFormat()

// gridvuejs reads its columns once, when it mounts: the grid is re-created (:key) on a language change.
const columns = computed<GridColumn[]>(() => [
  { field: 'number', title: t('purchases.columns.number') },
  { field: 'date', title: t('purchases.columns.date') },
  { field: 'supplier', title: t('purchases.columns.supplier') },
  { field: 'reference', title: t('purchases.columns.reference') },
  { field: 'status', title: t('purchases.columns.status') },
  { field: 'payment', title: t('purchases.columns.payment') },
  { field: 'items', title: t('purchases.columns.items') },
  { field: 'total', title: t('purchases.columns.total') },
  { field: 'balance', title: t('purchases.columns.balance') },
])

// Plain values the grid can sort on.
const rows = computed(() =>
  props.purchases.map((purchase) => ({
    id: purchase.id,
    number: purchase.number,
    date: purchase.date.getTime(),
    supplier: purchase.supplierName,
    reference: purchase.reference ?? '',
    status: purchase.status,
    payment: purchase.status === 'cancelled' ? '' : paymentStatus(purchase),
    items: purchase.items,
    total: purchase.total,
    balance: purchase.status === 'cancelled' ? 0 : purchase.total - purchase.paid,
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
          class="cursor-pointer rounded font-medium whitespace-nowrap text-[#1c64b8] underline-offset-4 outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('purchases.details.open', { number: row.number })"
          :aria-current="row.id === selectedId || undefined"
          dir="ltr"
          @click.stop="emit('open', row.id)"
        >
          {{ row.number }}
        </button>
      </template>

      <template #cell-date="{ row }">
        <span class="whitespace-nowrap">{{ shortDate(new Date(row.date)) }}</span>
      </template>

      <template #cell-supplier="{ row }">
        <span class="font-medium whitespace-nowrap">{{ row.supplier }}</span>
      </template>

      <template #cell-reference="{ row }">
        <span v-if="row.reference" class="text-muted-foreground whitespace-nowrap" dir="ltr">
          {{ row.reference }}
        </span>
        <span v-else class="text-muted-foreground">—</span>
      </template>

      <template #cell-status="{ row }">
        <PurchaseStatusBadge :status="row.status" />
      </template>

      <template #cell-payment="{ row }">
        <PaymentStatusBadge v-if="row.payment" :status="row.payment" />
        <span v-else class="text-muted-foreground">—</span>
      </template>

      <template #cell-items="{ row }">
        <span class="tabular-nums">{{ number(row.items) }}</span>
      </template>

      <template #cell-total="{ row }">
        <span
          class="font-semibold whitespace-nowrap tabular-nums"
          :class="row.status === 'cancelled' && 'text-muted-foreground line-through'"
        >
          {{ money(row.total) }}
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
    </GridTable>
  </div>
</template>
