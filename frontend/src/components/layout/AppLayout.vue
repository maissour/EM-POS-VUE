<script setup lang="ts">
import { computed, ref, watch, watchEffect } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { onKeyStroke, useLocalStorage, useMediaQuery, useScrollLock } from '@vueuse/core'

import logoUrl from '@/assets/em-pos-logo.png'
import AppSidebar from '@/components/layout/AppSidebar.vue'
import MenuToggleIcon from '@/components/layout/MenuToggleIcon.vue'

/**
 * Shell of the signed-in pages: sidebar + page.
 * - Desktop (lg and up): the sidebar sits beside the page and collapses to an icon rail; the choice is saved.
 * - Smaller screens: the sidebar is a drawer over the page, opened from the top bar, closed by the X,
 *   the backdrop, Escape or a navigation.
 * The sidebar is on the inline start side, so it moves to the right in Arabic.
 */
const { t } = useI18n()
const route = useRoute()

const isDesktop = useMediaQuery('(min-width: 1024px)')
const expanded = useLocalStorage('app:sidebar-expanded', true)
const drawerOpen = ref(false)

const open = computed(() => (isDesktop.value ? expanded.value : drawerOpen.value))
const collapsed = computed(() => isDesktop.value && !expanded.value)

function toggle(): void {
  if (isDesktop.value) expanded.value = !expanded.value
  else drawerOpen.value = !drawerOpen.value
}

function closeDrawer(): void {
  drawerOpen.value = false
}

watch(() => route.fullPath, closeDrawer)
watch(isDesktop, closeDrawer)
onKeyStroke('Escape', () => {
  if (drawerOpen.value) closeDrawer()
})

const scrollLocked = useScrollLock(typeof document === 'undefined' ? null : document.body)
watchEffect(() => {
  scrollLocked.value = !isDesktop.value && drawerOpen.value
})

const panelClass = computed(() =>
  isDesktop.value
    ? [
        'sticky top-0 h-svh transition-[width] duration-300 ease-in-out',
        expanded.value ? 'w-64' : 'w-18',
      ]
    : [
        'fixed inset-y-0 start-0 w-72 max-w-[85vw] transition-[translate,box-shadow] duration-300 ease-out',
        drawerOpen.value ? 'translate-x-0 shadow-2xl' : '-translate-x-full rtl:translate-x-full',
      ],
)
</script>

<template>
  <div class="flex min-h-svh bg-background">
    <Transition
      enter-active-class="transition-opacity duration-300"
      leave-active-class="transition-opacity duration-300"
      enter-from-class="opacity-0"
      leave-to-class="opacity-0"
    >
      <div
        v-if="!isDesktop && drawerOpen"
        class="fixed inset-0 z-40 bg-black/40 backdrop-blur-[2px]"
        aria-hidden="true"
        @click="closeDrawer"
      />
    </Transition>

    <div
      class="z-50 shrink-0 border-e border-sidebar-border"
      :class="panelClass"
      :inert="(!isDesktop && !drawerOpen) || undefined"
    >
      <AppSidebar :open="open" :collapsed="collapsed" @toggle="toggle" />
    </div>

    <div class="flex min-w-0 flex-1 flex-col">
      <header
        v-if="!isDesktop"
        class="sticky top-0 z-30 flex h-14 shrink-0 items-center gap-3 border-b bg-background/90 px-4 backdrop-blur"
      >
        <button
          type="button"
          class="flex size-10 items-center justify-center rounded-xl outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          aria-controls="app-sidebar"
          :aria-expanded="drawerOpen"
          :aria-label="drawerOpen ? t('nav.closeSidebar') : t('nav.openSidebar')"
          @click="toggle"
        >
          <MenuToggleIcon :open="drawerOpen" />
        </button>
        <img :src="logoUrl" alt="" width="28" height="28" class="size-7" />
        <span class="font-bold tracking-tight" dir="ltr">{{ t('app.name') }}</span>
      </header>

      <slot />
    </div>
  </div>
</template>
