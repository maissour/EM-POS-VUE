<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'
import type { TopProduct } from '@/types/home'

/** Best sellers of the week as thin horizontal bars (single series), value at the bar tip. */
const props = defineProps<{ products: TopProduct[] }>()

const { t } = useI18n()
const { number } = useFormat()

const max = computed(() => Math.max(...props.products.map((product) => product.quantity), 1))
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ t('dashboard.topProducts.title') }}</CardTitle>
      <CardDescription>{{ t('dashboard.topProducts.description') }}</CardDescription>
    </CardHeader>
    <CardContent>
      <p v-if="!products.length" class="py-6 text-center text-sm text-muted-foreground">
        {{ t('dashboard.topProducts.empty') }}
      </p>
      <ol v-else class="space-y-3.5">
        <li
          v-for="(product, index) in products"
          :key="`${index}-${product.name}`"
          :title="`${product.name}: ${t('dashboard.topProducts.sold', product.quantity)}`"
        >
          <div class="mb-1.5 flex items-baseline gap-2 text-sm">
            <span class="w-4 shrink-0 text-xs text-muted-foreground tabular-nums">{{
              index + 1
            }}</span>
            <span class="min-w-0 flex-1 truncate">{{ product.name }}</span>
          </div>
          <div class="flex items-center gap-2 ps-6">
            <div
              class="h-2.5 rounded-e-[4px] bg-[#257de0]"
              :style="{ width: `calc((100% - 3rem) * ${product.quantity / max})` }"
              aria-hidden="true"
            />
            <span class="text-xs font-medium tabular-nums">
              <span class="sr-only">{{ t('dashboard.topProducts.sold', product.quantity) }}</span>
              <span aria-hidden="true">{{ number(product.quantity) }}</span>
            </span>
          </div>
        </li>
      </ol>
    </CardContent>
  </Card>
</template>
