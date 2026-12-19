<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { GridTable, type GridColumn } from 'gridvuejs'
import { faTriangleExclamation } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import '@/assets/gridvuejs-theme.css'
import SupplierStatusBadge from '@/components/suppliers/SupplierStatusBadge.vue'
import { useFormat } from '@/composables/useFormat'
import type { ProductCategory } from '@/data/pos.mock'
import type { SupplierStatus } from '@/stores/suppliers'

export interface SupplierRow {
  id: number
  name: string
  phone: string
  contact: string | null
  categories: ProductCategory[]
  active: boolean
  /** Timestamp of the last delivery; 0 = none. */
  lastDelivery: number
  /** Received in the last 30 days. */
  bought: number
  /** Products of this supplier at or below their alert threshold. */
  lowStock: number
  balance: number
  overdue: number
  status: SupplierStatus
}

/**
 * Suppliers in a gridvuejs table (10 per page, sortable by clicking a header).
 * A click on a row, or on the supplier's name (keyboard), opens the supplier.
 */
defineProps<{ rows: SupplierRow[]; selectedId: number | null }>()
const emit = defineEmits<{ open: [id: number] }>()

const { t, locale } = useI18n()
const { money, number, daysAgo } = useFormat()

// gridvuejs reads its columns once, when it mounts: the grid is re-created (:key) on a language change.
const columns = computed<GridColumn[]>(() => [
  { field: 'name', title: t('suppliers.columns.name') },
  { field: 'categories', title: t('suppliers.columns.categories') },
  { field: 'lastDelivery', title: t('suppliers.columns.lastDelivery') },
  { field: 'bought', title: t('suppliers.columns.bought') },
  { field: 'lowStock', title: t('suppliers.columns.lowStock') },
  { field: 'balance', title: t('suppliers.columns.balance') },
  { field: 'status', title: t('suppliers.columns.status') },
])

function onSelectedRows(selected: SupplierRow[]): void {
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
        <div class="min-w-52">
          <span class="flex items-center gap-2">
            <button
              type="button"
              class="cursor-pointer rounded text-start font-medium outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50"
              :aria-current="row.id === selectedId || undefined"
              @click.stop="emit('open', row.id)"
            >
              {{ row.name }}
            </button>
            <span
              v-if="!row.active"
              class="rounded-md bg-muted px-1.5 py-0.5 text-xs font-medium text-muted-foreground"
            >
              {{ t('suppliers.inactive') }}
            </span>
          </span>
          <p class="text-xs text-muted-foreground">
            <span v-if="row.contact">{{ row.contact }} · </span>
            <span dir="ltr">{{ row.phone }}</span>
          </p>
        </div>
      </template>

      <template #cell-categories="{ row }">
        <span class="flex flex-wrap gap-1">
          <span
            v-for="category in row.categories"
            :key="category"
            class="rounded-md bg-muted px-1.5 py-0.5 text-xs whitespace-nowrap"
          >
            {{ t(`products.categories.${category}`) }}
          </span>
        </span>
      </template>

      <template #cell-lastDelivery="{ row }">
        <span class="whitespace-nowrap text-muted-foreground">
          {{ row.lastDelivery ? daysAgo(new Date(row.lastDelivery)) : t('suppliers.never') }}
        </span>
      </template>

      <template #cell-bought="{ row }">
        <span class="font-medium whitespace-nowrap tabular-nums">{{ money(row.bought) }}</span>
      </template>

      <template #cell-lowStock="{ row }">
        <span
          v-if="row.lowStock"
          class="inline-flex items-center gap-1 rounded-md bg-amber-50 px-1.5 py-0.5 text-xs font-medium whitespace-nowrap text-amber-800"
        >
          <FontAwesomeIcon :icon="faTriangleExclamation" class="size-2.5" />
          {{ t('suppliers.products', row.lowStock) }}
        </span>
        <span v-else class="text-muted-foreground">{{ number(0) }}</span>
      </template>

      <template #cell-balance="{ row }">
        <span
          class="block whitespace-nowrap tabular-nums"
          :class="row.balance > 0 ? 'font-semibold' : 'text-muted-foreground'"
        >
          {{ money(row.balance) }}
        </span>
        <span v-if="row.overdue" class="block text-xs whitespace-nowrap text-red-700">
          {{ t('suppliers.overdueShort', { amount: money(row.overdue) }) }}
        </span>
      </template>

      <template #cell-status="{ row }">
        <SupplierStatusBadge :status="row.status" />
      </template>
    </GridTable>
  </div>
</template>
