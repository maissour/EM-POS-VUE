<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faClock } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'
import type { OpenInvoice } from '@/stores/suppliers'

/** Invoices to pay soon (and the late ones), by due date. Click one to open its supplier. */
defineProps<{ invoices: OpenInvoice[] }>()
const emit = defineEmits<{ open: [supplierId: number] }>()

const { t } = useI18n()
const { money, daysAgo } = useFormat()
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ t('suppliers.due.title') }}</CardTitle>
      <CardDescription>{{ t('suppliers.due.description') }}</CardDescription>
    </CardHeader>
    <CardContent>
      <p
        v-if="!invoices.length"
        class="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground"
      >
        {{ t('suppliers.due.empty') }}
      </p>
      <ul v-else class="-mx-2 space-y-1">
        <li v-for="invoice in invoices" :key="invoice.purchase.id">
          <button
            type="button"
            class="flex w-full cursor-pointer items-center gap-3 rounded-lg px-2 py-2 text-start outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
            @click="emit('open', invoice.purchase.supplierId)"
          >
            <span class="min-w-0 flex-1">
              <span class="block truncate text-sm font-medium">
                {{ invoice.purchase.supplierName }}
              </span>
              <span class="block text-xs text-muted-foreground">
                <span dir="ltr">{{ invoice.purchase.number }}</span> ·
                <span
                  v-if="invoice.overdue"
                  class="inline-flex items-center gap-1 font-medium text-red-700"
                >
                  <FontAwesomeIcon :icon="faClock" class="size-2.5" />
                  {{ t('suppliers.due.late', { when: daysAgo(invoice.due) }) }}
                </span>
                <span v-else>{{ t('suppliers.due.when', { when: daysAgo(invoice.due) }) }}</span>
              </span>
            </span>
            <span class="shrink-0 text-sm font-semibold tabular-nums">
              {{ money(invoice.balance) }}
            </span>
          </button>
        </li>
      </ul>
    </CardContent>
  </Card>
</template>
