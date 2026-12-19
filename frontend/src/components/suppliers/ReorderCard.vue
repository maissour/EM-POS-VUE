<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import { faCartPlus } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export interface ReorderRow {
  supplierId: number
  name: string
  /** Products at or below their alert threshold, still in stock. */
  low: number
  out: number
}

/** Suppliers whose products run low, with a button that starts the order. */
defineProps<{ rows: ReorderRow[] }>()
const emit = defineEmits<{ open: [supplierId: number] }>()

const { t } = useI18n()
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ t('suppliers.reorder.title') }}</CardTitle>
      <CardDescription>{{ t('suppliers.reorder.description') }}</CardDescription>
    </CardHeader>
    <CardContent>
      <p
        v-if="!rows.length"
        class="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground"
      >
        {{ t('suppliers.reorder.empty') }}
      </p>
      <ul v-else class="-mx-2 space-y-1">
        <li
          v-for="row in rows"
          :key="row.supplierId"
          class="flex items-center gap-2 rounded-lg px-2 py-1.5 transition-colors hover:bg-muted"
        >
          <button
            type="button"
            class="min-w-0 flex-1 cursor-pointer rounded text-start outline-none focus-visible:ring-3 focus-visible:ring-ring/50"
            @click="emit('open', row.supplierId)"
          >
            <span class="block truncate text-sm font-medium">{{ row.name }}</span>
            <span class="block text-xs text-muted-foreground">
              <span v-if="row.out" class="font-medium text-red-700">
                {{ t('suppliers.reorder.out', row.out) }}
              </span>
              <span v-if="row.out && row.low"> · </span>
              <span v-if="row.low">{{ t('suppliers.reorder.low', row.low) }}</span>
            </span>
          </button>
          <RouterLink
            :to="{ name: 'purchase-new', query: { supplier: row.supplierId, restock: 1 } }"
            class="flex h-8 shrink-0 items-center gap-1.5 rounded-lg border bg-background px-2.5 text-xs font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          >
            <FontAwesomeIcon :icon="faCartPlus" class="size-3" />
            {{ t('suppliers.reorder.order') }}
          </RouterLink>
        </li>
      </ul>
    </CardContent>
  </Card>
</template>
