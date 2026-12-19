<script setup lang="ts">
import { faBars, faXmark } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

/**
 * Font Awesome bars when closed, X when open. Both icons are stacked and swap with a rotate + fade.
 * Decorative: the button around it carries the accessible label.
 */
defineProps<{ open: boolean }>()

const iconClass =
  'absolute inset-0 m-auto size-4.5 transition-[opacity,rotate,scale] duration-300 ease-in-out'
</script>

<template>
  <span aria-hidden="true" class="relative block size-5">
    <FontAwesomeIcon
      :icon="faBars"
      :class="[
        iconClass,
        open ? 'scale-50 -rotate-90 opacity-0' : 'scale-100 rotate-0 opacity-100',
      ]"
    />
    <FontAwesomeIcon
      :icon="faXmark"
      :class="[iconClass, open ? 'scale-100 rotate-0 opacity-100' : 'scale-50 rotate-90 opacity-0']"
    />
  </span>
</template>
