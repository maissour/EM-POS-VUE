<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faTruckFast } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'
import type { Purchase } from '@/data/purchases.mock'

/** Orders not delivered yet, soonest first; late ones are flagged. Click one to open it. */
defineProps<{ orders: Purchase[] }>()
const emit = defineEmits<{ open: [id: number] }>()

const { t } = useI18n()
const { money, daysAgo } = useFormat()

const startOfToday = new Date().setHours(0, 0, 0, 0)
const isLate = (order: Purchase) => !!order.expectedAt && order.expectedAt.getTime() < startOfToday
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ t('purchases.expected.title') }}</CardTitle>
      <CardDescription>{{ t('purchases.expected.description', orders.length) }}</CardDescription>
    </CardHeader>
    <CardContent>
      <p
        v-if="!orders.length"
        class="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground"
      >
        {{ t('purchases.expected.empty') }}
      </p>
      <ul v-else class="-mx-2 space-y-1">
        <li v-for="order in orders" :key="order.id">
          <button
            type="button"
            class="flex w-full cursor-pointer items-center gap-3 rounded-lg px-2 py-2 text-start outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
            @click="emit('open', order.id)"
          >
            <span
              class="flex size-9 shrink-0 items-center justify-center rounded-lg bg-sky-50 text-sky-700"
              aria-hidden="true"
            >
              <FontAwesomeIcon :icon="faTruckFast" class="size-3.5" />
            </span>
            <span class="min-w-0 flex-1">
              <span class="block truncate text-sm font-medium">{{ order.supplierName }}</span>
              <span class="block text-xs text-muted-foreground">
                <span dir="ltr">{{ order.number }}</span> ·
                <span :class="isLate(order) && 'font-medium text-red-700'">
                  {{
                    isLate(order)
                      ? t('purchases.expected.late', { when: daysAgo(order.expectedAt!) })
                      : t('purchases.expected.due', { when: daysAgo(order.expectedAt!) })
                  }}
                </span>
              </span>
            </span>
            <span class="shrink-0 text-sm font-semibold tabular-nums">{{
              money(order.total)
            }}</span>
          </button>
        </li>
      </ul>
    </CardContent>
  </Card>
</template>
