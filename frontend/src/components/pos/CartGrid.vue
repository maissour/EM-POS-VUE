<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { faBasketShopping, faMinus, faPlus, faTrashCan } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import { GridTable, type GridColumn } from 'gridvuejs'

import '@/assets/gridvuejs-theme.css'
import { useFormat } from '@/composables/useFormat'
import type { CartLine } from '@/composables/useCart'

/** Lines of the current sale in a gridvuejs table, with quantity steppers and a remove button. */
defineProps<{ lines: CartLine[]; lastLineId: number | null }>()
const emit = defineEmits<{ setQuantity: [id: number, quantity: number]; remove: [id: number] }>()

const { t, locale } = useI18n()
const { money } = useFormat()

// gridvuejs reads its columns once, when it mounts: the grid is re-created (:key) on a language change.
const columns = computed<GridColumn[]>(() => [
  { field: 'name', title: t('pos.cart.product') },
  { field: 'price', title: t('pos.cart.price') },
  { field: 'quantity', title: t('pos.cart.quantity') },
  { field: 'total', title: t('pos.cart.total') },
  { field: 'actions', title: '' },
])

function onQuantityInput(line: CartLine, event: Event): void {
  const value = Math.floor(Number((event.target as HTMLInputElement).value))
  if (Number.isFinite(value)) emit('setQuantity', line.id, value)
}

const stepClass =
  'flex size-7 cursor-pointer items-center justify-center rounded-md border bg-background text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50'
</script>

<template>
  <div
    v-if="!lines.length"
    class="flex flex-col items-center justify-center gap-3 rounded-xl border border-dashed bg-card p-10 text-center"
  >
    <span
      class="flex size-14 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
      aria-hidden="true"
    >
      <FontAwesomeIcon :icon="faBasketShopping" class="size-6" />
    </span>
    <p class="font-medium">{{ t('pos.cart.emptyTitle') }}</p>
    <p class="max-w-xs text-sm text-muted-foreground">{{ t('pos.cart.emptyText') }}</p>
  </div>

  <div v-else class="app-grid">
    <GridTable :key="locale" :columns="columns" :data-items="lines" row-id="id">
      <template #cell-name="{ row }">
        <div class="flex min-w-48 items-center gap-2">
          <span
            class="size-1.5 shrink-0 rounded-full transition-colors"
            :class="row.id === lastLineId ? 'bg-[#257de0]' : 'bg-transparent'"
            aria-hidden="true"
          />
          <div class="min-w-0">
            <p class="truncate font-medium">{{ row.name }}</p>
            <p v-if="row.barcode" class="text-xs text-muted-foreground" dir="ltr">
              {{ row.barcode }}
            </p>
          </div>
        </div>
      </template>

      <template #cell-price="{ row }">
        <span class="tabular-nums">{{ money(row.price) }}</span>
      </template>

      <template #cell-quantity="{ row }">
        <div class="flex items-center gap-1.5" @click.stop>
          <button
            type="button"
            :class="stepClass"
            :aria-label="t('pos.cart.decrease', { name: row.name })"
            @click="emit('setQuantity', row.id, row.quantity - 1)"
          >
            <FontAwesomeIcon :icon="faMinus" class="size-3" />
          </button>
          <input
            type="number"
            min="0"
            inputmode="numeric"
            :value="row.quantity"
            :aria-label="t('pos.cart.quantityOf', { name: row.name })"
            class="h-7 w-12 rounded-md border bg-background text-center text-sm font-semibold tabular-nums outline-none [appearance:textfield] focus-visible:ring-3 focus-visible:ring-ring/50 [&::-webkit-inner-spin-button]:appearance-none"
            @change="onQuantityInput(row, $event)"
          />
          <button
            type="button"
            :class="stepClass"
            :aria-label="t('pos.cart.increase', { name: row.name })"
            @click="emit('setQuantity', row.id, row.quantity + 1)"
          >
            <FontAwesomeIcon :icon="faPlus" class="size-3" />
          </button>
        </div>
      </template>

      <template #cell-total="{ row }">
        <span
          :key="row.total"
          class="inline-block font-semibold tabular-nums duration-300 animate-in fade-in zoom-in-95"
        >
          {{ money(row.total) }}
        </span>
      </template>

      <template #cell-actions="{ row }">
        <button
          type="button"
          class="flex size-8 cursor-pointer items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-destructive/10 hover:text-destructive focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('pos.cart.remove', { name: row.name })"
          :title="t('pos.cart.remove', { name: row.name })"
          @click.stop="emit('remove', row.id)"
        >
          <FontAwesomeIcon :icon="faTrashCan" class="size-3.5" />
        </button>
      </template>
    </GridTable>
  </div>
</template>
