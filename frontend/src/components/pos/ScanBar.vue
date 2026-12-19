<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { faBarcode } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { useFormat } from '@/composables/useFormat'
import type { Product } from '@/data/pos.mock'

/**
 * The till's main input. A scanner types the barcode and Enter here; the cashier can also type part of
 * a name or barcode and pick a result (arrows + Enter, or click). "3*code" adds 3 at once.
 */
const props = defineProps<{
  products: Product[]
  /** Price shown in the results; the selling price by default (the purchase screen shows the cost). */
  priceOf?: (product: Product) => number
}>()
const emit = defineEmits<{
  /** Enter on text that is not a picked result: the parent looks it up (barcode, quantity prefix). */
  submit: [text: string]
  pick: [product: Product, quantity: number]
}>()

const { t } = useI18n()
const { money, number } = useFormat()

const input = ref<HTMLInputElement | null>(null)
const query = ref('')
const focused = ref(false)
const active = ref(0)

/** "3*abc" or "3x abc" → quantity 3 and the search text. */
const parsed = computed(() => {
  const match = /^(\d{1,3})\s*[*xX×]\s*(.+)$/.exec(query.value.trim())
  return match
    ? { quantity: Number(match[1]), text: match[2]!.trim() }
    : { quantity: 1, text: query.value.trim() }
})

const results = computed(() => {
  const text = parsed.value.text.toLowerCase()
  if (text.length < 2 || /^\d{8,}$/.test(text)) return []
  return props.products
    .filter(
      (product) => product.name.toLowerCase().includes(text) || product.barcode?.startsWith(text),
    )
    .slice(0, 8)
})

const showResults = computed(
  () => focused.value && parsed.value.text.length >= 2 && !/^\d{8,}$/.test(parsed.value.text),
)

watch(results, () => (active.value = 0))

function pick(product: Product): void {
  emit('pick', product, parsed.value.quantity)
  query.value = ''
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'ArrowDown' && showResults.value && results.value.length) {
    event.preventDefault()
    active.value = (active.value + 1) % results.value.length
  } else if (event.key === 'ArrowUp' && showResults.value && results.value.length) {
    event.preventDefault()
    active.value = (active.value - 1 + results.value.length) % results.value.length
  } else if (event.key === 'Escape') {
    query.value = ''
  } else if (event.key === 'Enter') {
    event.preventDefault()
    const chosen = showResults.value ? results.value[active.value] : undefined
    if (chosen) {
      pick(chosen)
    } else if (query.value.trim()) {
      emit('submit', query.value.trim())
      query.value = ''
    }
  }
}

defineExpose({ focus: () => input.value?.focus() })
</script>

<template>
  <div class="relative">
    <label for="pos-scan" class="sr-only">{{ t('pos.scan.label') }}</label>
    <div
      class="flex h-14 items-center gap-3 rounded-xl border bg-card px-4 shadow-xs transition-shadow focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/40"
    >
      <FontAwesomeIcon :icon="faBarcode" class="size-5 shrink-0 text-muted-foreground" />
      <input
        id="pos-scan"
        ref="input"
        v-model="query"
        type="text"
        autocomplete="off"
        spellcheck="false"
        role="combobox"
        aria-autocomplete="list"
        aria-controls="pos-scan-results"
        :aria-expanded="showResults"
        :aria-activedescendant="
          showResults && results[active] ? `pos-result-${results[active]!.id}` : undefined
        "
        :placeholder="t('pos.scan.placeholder')"
        class="h-full min-w-0 flex-1 bg-transparent text-base outline-none placeholder:text-muted-foreground"
        @focus="focused = true"
        @blur="focused = false"
        @keydown="onKeydown"
      />
      <kbd
        class="hidden shrink-0 rounded-md border bg-muted px-1.5 py-0.5 font-mono text-[0.7rem] text-muted-foreground sm:block"
        dir="ltr"
      >
        F2
      </kbd>
    </div>

    <ul
      v-if="showResults"
      id="pos-scan-results"
      role="listbox"
      class="absolute inset-x-0 top-full z-30 mt-1.5 max-h-80 overflow-auto rounded-xl bg-popover p-1.5 text-popover-foreground shadow-lg ring-1 ring-foreground/10"
    >
      <li
        v-for="(product, index) in results"
        :id="`pos-result-${product.id}`"
        :key="product.id"
        role="option"
        :aria-selected="index === active"
        class="flex cursor-pointer items-center gap-3 rounded-lg px-3 py-2"
        :class="index === active ? 'bg-accent' : ''"
        @mousedown.prevent="pick(product)"
        @mousemove="active = index"
      >
        <div class="min-w-0 flex-1">
          <p class="truncate text-sm font-medium">{{ product.name }}</p>
          <p class="text-xs text-muted-foreground">
            <span v-if="product.barcode" dir="ltr">{{ product.barcode }} · </span>
            {{ t('pos.scan.inStock', { n: number(product.stock) }) }}
          </p>
        </div>
        <span class="shrink-0 text-sm font-semibold tabular-nums">{{
          money(priceOf ? priceOf(product) : product.price)
        }}</span>
      </li>
      <li v-if="!results.length" class="px-3 py-2 text-sm text-muted-foreground">
        {{ t('pos.scan.noResults') }}
      </li>
    </ul>
  </div>
</template>
