<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { faGlobe } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { LOCALES, isLocale, setLocale } from '@/plugins/i18n'

/** Dropdown list of the available languages. The choice is saved and applies to every page. */
const { t, locale } = useI18n()

const selected = computed({
  get: () => locale.value,
  set: (value: unknown) => {
    if (isLocale(value)) setLocale(value)
  },
})
</script>

<template>
  <Select v-model="selected">
    <SelectTrigger :aria-label="t('language.label')" class="h-10! min-w-40">
      <FontAwesomeIcon :icon="faGlobe" class="text-muted-foreground" />
      <SelectValue class="flex-1 text-start" />
    </SelectTrigger>
    <SelectContent position="popper">
      <SelectItem
        v-for="item in LOCALES"
        :key="item.code"
        :value="item.code"
        :lang="item.code"
        :dir="item.dir"
      >
        {{ item.name }}
      </SelectItem>
    </SelectContent>
  </Select>
</template>
