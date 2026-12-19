<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faTriangleExclamation } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'

export interface SupplierBalance {
  supplierId: number
  name: string
  /** Still to pay, all invoices together. */
  balance: number
  /** Part of the balance past its due date. */
  overdue: number
  /** Next due date among the open invoices. */
  nextDue: Date | null
}

/** What the shop owes each supplier, largest first. Click one to list its purchases. */
defineProps<{ balances: SupplierBalance[] }>()
const emit = defineEmits<{ select: [name: string] }>()

const { t } = useI18n()
const { money, daysAgo } = useFormat()
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ t('purchases.balances.title') }}</CardTitle>
      <CardDescription>{{ t('purchases.balances.description') }}</CardDescription>
    </CardHeader>
    <CardContent>
      <p
        v-if="!balances.length"
        class="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground"
      >
        {{ t('purchases.balances.empty') }}
      </p>
      <ul v-else class="-mx-2 space-y-1">
        <li v-for="row in balances" :key="row.supplierId">
          <button
            type="button"
            class="flex w-full cursor-pointer items-center gap-3 rounded-lg px-2 py-2 text-start outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
            :title="t('purchases.balances.show', { name: row.name })"
            @click="emit('select', row.name)"
          >
            <span class="min-w-0 flex-1">
              <span class="block truncate text-sm font-medium">{{ row.name }}</span>
              <span
                v-if="row.overdue > 0"
                class="mt-0.5 inline-flex items-center gap-1 rounded-md bg-red-50 px-1.5 py-0.5 text-xs font-medium text-red-700"
              >
                <FontAwesomeIcon :icon="faTriangleExclamation" class="size-2.5" />
                {{ t('purchases.balances.overdue', { amount: money(row.overdue) }) }}
              </span>
              <span v-else-if="row.nextDue" class="block text-xs text-muted-foreground">
                {{ t('purchases.balances.nextDue', { when: daysAgo(row.nextDue) }) }}
              </span>
            </span>
            <span class="shrink-0 text-sm font-semibold tabular-nums">{{
              money(row.balance)
            }}</span>
          </button>
        </li>
      </ul>
    </CardContent>
  </Card>
</template>
