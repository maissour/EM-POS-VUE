<script setup lang="ts">
import { useTemplateRef } from 'vue'
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Input } from '@/components/ui/input'

/** shadcn Input with a leading Font Awesome icon. Other attributes (id, type, autocomplete...) go to the input. */
defineOptions({ inheritAttrs: false })

const model = defineModel<string>({ required: true })
defineProps<{ icon: IconDefinition }>()

const input = useTemplateRef<{ $el: HTMLInputElement }>('input')

defineExpose({
  focus: () => input.value?.$el.focus(),
  /** Focuses the field and selects its text, ready to be retyped. */
  select: () => input.value?.$el.select(),
})
</script>

<template>
  <div class="relative">
    <FontAwesomeIcon
      :icon="icon"
      class="pointer-events-none absolute start-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
    />
    <Input ref="input" v-model="model" v-bind="$attrs" class="h-10 ps-9" />
  </div>
</template>
