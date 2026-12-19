<script setup lang="ts">
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { Badge } from '@/components/ui/badge'

defineProps<{
  icon: IconDefinition
  /** Short status label shown above the title, e.g. "Error 404". */
  code: string
  title: string
  description: string
}>()
</script>

<template>
  <main
    class="relative isolate flex min-h-svh items-center justify-center overflow-hidden bg-background px-6 py-16"
  >
    <!-- Decorative background: soft glow and a faded grid. -->
    <div
      aria-hidden="true"
      class="pointer-events-none absolute inset-0 -z-10 bg-[radial-gradient(ellipse_at_top,var(--color-muted),transparent_65%)]"
    />
    <div
      aria-hidden="true"
      class="pointer-events-none absolute inset-0 -z-10 bg-[linear-gradient(to_right,var(--color-border)_1px,transparent_1px),linear-gradient(to_bottom,var(--color-border)_1px,transparent_1px)] mask-[radial-gradient(ellipse_at_center,black_20%,transparent_70%)] bg-size-[48px_48px]"
    />

    <section class="mx-auto flex w-full max-w-lg flex-col items-center text-center">
      <slot name="hero">
        <div
          class="mb-8 flex size-16 items-center justify-center rounded-2xl bg-card text-foreground shadow-sm ring-1 ring-foreground/10"
        >
          <FontAwesomeIcon :icon="icon" class="size-7" />
        </div>
      </slot>

      <Badge variant="outline" class="mb-4 bg-background/80 font-mono tracking-wide uppercase">
        {{ code }}
      </Badge>

      <h1 class="text-3xl font-semibold tracking-tight text-balance sm:text-4xl">{{ title }}</h1>
      <p class="mt-4 max-w-md text-base text-pretty text-muted-foreground">{{ description }}</p>

      <slot />

      <div class="mt-10 flex w-full flex-col-reverse justify-center gap-3 sm:w-auto sm:flex-row">
        <slot name="actions" />
      </div>
    </section>
  </main>
</template>
