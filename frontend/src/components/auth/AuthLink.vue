<script setup lang="ts">
import { RouterLink, type RouteLocationRaw } from 'vue-router'

/** Inline text link used on the auth pages ("Forgot password?", "Create an account"...). */
withDefaults(defineProps<{ to: RouteLocationRaw; muted?: boolean }>(), { muted: false })
</script>

<template>
  <RouterLink
    :to="to"
    class="rounded-sm font-medium underline-offset-4 outline-none hover:underline focus-visible:ring-3 focus-visible:ring-ring/50"
    :class="muted ? 'text-muted-foreground hover:text-foreground' : 'text-foreground'"
  >
    <slot />
  </RouterLink>
</template>
