<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { faLayerGroup } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import DigitalBackdrop from '@/components/layout/DigitalBackdrop.vue'

/** Split layout of the auth pages: decorative panel on large screens, the page content on the right. */
withDefaults(defineProps<{ width?: 'sm' | 'md' }>(), { width: 'sm' })

const { t } = useI18n()
</script>

<template>
  <main class="grid min-h-svh bg-background lg:grid-cols-[1.05fr_1fr]">
    <!-- Decorative CSS-only panel (large screens), hidden from screen readers. -->
    <aside class="relative hidden overflow-hidden bg-[#02040c] lg:block" aria-hidden="true">
      <DigitalBackdrop />
    </aside>

    <section class="relative flex items-center justify-center px-4 py-12 sm:px-8">
      <div
        aria-hidden="true"
        class="pointer-events-none absolute inset-0 -z-10 bg-[radial-gradient(ellipse_at_top,var(--color-muted),transparent_60%)] lg:hidden"
      />

      <div class="w-full" :class="width === 'md' ? 'max-w-md' : 'max-w-sm'">
        <div class="mb-8 flex items-center justify-center gap-3 lg:hidden">
          <div
            class="flex size-10 items-center justify-center rounded-xl bg-primary text-primary-foreground"
          >
            <FontAwesomeIcon :icon="faLayerGroup" class="size-5" />
          </div>
          <span class="text-lg font-semibold tracking-tight">{{ t('app.name') }}</span>
        </div>

        <slot />
      </div>
    </section>
  </main>
</template>
