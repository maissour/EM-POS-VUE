<script setup lang="ts">
import type { HTMLAttributes } from 'vue'

import { faCircleNotch } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import { cn } from 'cn'

const props = defineProps<{
  class?: HTMLAttributes['class']
}>()
</script>

<template>
  <FontAwesomeIcon
    :icon="faCircleNotch"
    spin
    role="status"
    aria-label="Loading"
    :class="cn('size-4', props.class)"
  />
</template>
