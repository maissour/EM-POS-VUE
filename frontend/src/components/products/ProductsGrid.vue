<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { GridTable, type GridColumn } from 'gridvuejs'

import '@/assets/gridvuejs-theme.css'
import StockBadge from '@/components/products/StockBadge.vue'
import { useFormat } from '@/composables/useFormat'
import { stockLevel, type CatalogProduct } from '@/stores/products'

/**
 * Products in a gridvuejs table (10 per page, sortable by clicking a header).
 * A click on a row, or on the product name (keyboard), opens the product.
 */
const props = defineProps<{ products: CatalogProduct[]; selectedId: number | null }>()
const emit = defineEmits<{ open: [id: number] }>()

const { t, locale } = useI18n()
const { money, number, percent } = useFormat()

// gridvuejs reads its columns once, when it mounts: the grid is re-created (:key) on a language change.
const columns = computed<GridColumn[]>(() => [
  { field: 'name', title: t('products.columns.name') },
  { field: 'category', title: t('products.columns.category') },
  { field: 'cost', title: t('products.columns.cost') },
  { field: 'price', title: t('products.columns.price') },
  { field: 'margin', title: t('products.columns.margin') },
  { field: 'stock', title: t('products.columns.stock') },
  { field: 'level', title: t('products.columns.level') },
])

// Plain values the grid can sort on.
const rows = computed(() =>
  props.products.map((product) => ({
    id: product.id,
    name: product.name,
    barcode: product.barcode,
    active: product.active,
    category: t(`products.categories.${product.category}`),
    cost: product.cost,
    price: product.price,
    margin: product.price ? (product.price - product.cost) / product.price : 0,
    stock: product.stock,
    minStock: product.minStock,
    level: stockLevel(product),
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
      <template #cell-name="{ row }">
        <div class="min-w-52">
          <button
            type="button"
            class="cursor-pointer rounded text-start font-medium outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50"
            :class="!row.active && 'text-muted-foreground'"
            :aria-current="row.id === selectedId || undefined"
            @click.stop="emit('open', row.id)"
          >
            {{ row.name }}
          </button>
          <span
            v-if="!row.active"
            class="ms-2 rounded bg-muted px-1.5 py-0.5 text-[0.7rem] font-medium text-muted-foreground"
          >
            {{ t('products.inactive') }}
          </span>
          <p class="text-xs text-muted-foreground rtl:text-right" dir="ltr">
            {{ row.barcode ?? t('products.noBarcode') }}
          </p>
        </div>
      </template>

      <template #cell-category="{ row }">
        <span class="whitespace-nowrap text-muted-foreground">{{ row.category }}</span>
      </template>

      <template #cell-cost="{ row }">
        <span class="whitespace-nowrap text-muted-foreground tabular-nums">{{
          money(row.cost)
        }}</span>
      </template>

      <template #cell-price="{ row }">
        <span class="font-semibold whitespace-nowrap tabular-nums">{{ money(row.price) }}</span>
      </template>

      <template #cell-margin="{ row }">
        <span
          class="tabular-nums"
          :class="row.margin < 0 ? 'font-medium text-red-700' : 'text-muted-foreground'"
          dir="ltr"
        >
          {{ percent(row.margin) }}
        </span>
      </template>

      <template #cell-stock="{ row }">
        <span class="whitespace-nowrap tabular-nums">
          <span class="font-semibold">{{ number(row.stock) }}</span>
          <span class="text-xs text-muted-foreground">
            / {{ t('products.minShort', { n: number(row.minStock) }) }}
          </span>
        </span>
      </template>

      <template #cell-level="{ row }">
        <StockBadge :level="row.level" />
      </template>
    </GridTable>
  </div>
</template>
