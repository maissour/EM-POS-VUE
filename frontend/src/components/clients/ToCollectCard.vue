<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faPhone } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import CreditStatusBadge from '@/components/clients/CreditStatusBadge.vue'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'
import type { ClientAccount, ClientRecord } from '@/stores/clients'

export interface CollectRow {
  client: ClientRecord
  account: ClientAccount
}

/** Clients who owe money, largest balance first, with a call button. Click one to open it. */
defineProps<{ rows: CollectRow[] }>()
const emit = defineEmits<{ open: [id: number] }>()

const { t } = useI18n()
const { money, daysAgo } = useFormat()
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ t('clients.collect.title') }}</CardTitle>
      <CardDescription>{{ t('clients.collect.description') }}</CardDescription>
    </CardHeader>
    <CardContent>
      <p
        v-if="!rows.length"
        class="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground"
      >
        {{ t('clients.collect.empty') }}
      </p>
      <ul v-else class="-mx-2 space-y-1">
        <li v-for="row in rows" :key="row.client.id" class="flex items-center gap-1">
          <button
            type="button"
            class="flex min-w-0 flex-1 cursor-pointer items-center gap-3 rounded-lg px-2 py-2 text-start outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
            @click="emit('open', row.client.id)"
          >
            <span class="min-w-0 flex-1">
              <span class="block truncate text-sm font-medium">{{ row.client.name }}</span>
              <span
                class="mt-0.5 flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground"
              >
                <CreditStatusBadge :status="row.account.status" />
                <span v-if="row.account.oldestUnpaid">
                  {{ t('clients.collect.since', { when: daysAgo(row.account.oldestUnpaid) }) }}
                </span>
              </span>
            </span>
            <span class="shrink-0 text-sm font-semibold tabular-nums">
              {{ money(row.account.balance) }}
            </span>
          </button>
          <a
            :href="`tel:${row.client.phone.replace(/\s/g, '')}`"
            class="flex size-9 shrink-0 items-center justify-center rounded-lg text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
            :aria-label="t('clients.call', { name: row.client.name })"
            :title="t('clients.call', { name: row.client.name })"
          >
            <FontAwesomeIcon :icon="faPhone" class="size-3.5 rtl:-scale-x-100" />
          </a>
        </li>
      </ul>
    </CardContent>
  </Card>
</template>
