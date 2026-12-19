<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import {
  faBoxesStacked,
  faCartShopping,
  faCashRegister,
  faChevronUp,
  faGear,
  faHouse,
  faRightFromBracket,
  faScrewdriverWrench,
  faTruckField,
  faUsers,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'
import {
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuPortal,
  DropdownMenuRoot,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from 'reka-ui'

import logoUrl from '@/assets/em-pos-logo.png'
import MenuToggleIcon from '@/components/layout/MenuToggleIcon.vue'
import { Spinner } from '@/components/ui/spinner'
import { LOCALES, setLocale } from '@/plugins/i18n'
import { useAuthStore } from '@/stores/auth'

/**
 * Content of the application sidebar: brand and toggle, main links, language, user card (opens the
 * account menu with Settings) and sign out.
 * - open: the toggle shows an X (expanded on desktop, drawer shown on mobile), three bars otherwise.
 * - collapsed: desktop icon rail; labels fade out and show as tooltips on hover/focus.
 */
const props = defineProps<{ open: boolean; collapsed: boolean }>()
const emit = defineEmits<{ toggle: [] }>()

const { t, locale } = useI18n()
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

// Only Home exists so far: the other paths show the 404 page until their pages are created.
const items = [
  { to: '/home', label: 'nav.home', icon: faHouse },
  { to: '/service', label: 'nav.service', icon: faScrewdriverWrench },
  { to: '/sales', label: 'nav.sales', icon: faCashRegister },
  { to: '/purchases', label: 'nav.purchases', icon: faCartShopping },
  { to: '/products', label: 'nav.product', icon: faBoxesStacked },
  { to: '/clients', label: 'nav.client', icon: faUsers },
  { to: '/suppliers', label: 'nav.supplier', icon: faTruckField },
] as const

function isActive(path: string): boolean {
  if (route.name === 'not-found') return false
  return route.path === path || route.path.startsWith(`${path}/`)
}

const initials = computed(() => {
  const words = auth.user?.fullName.trim().split(/\s+/).filter(Boolean) ?? []
  return words
    .slice(0, 2)
    .map((word) => word[0]!.toUpperCase())
    .join('')
})

/** Account menu (opened from the user card): above the card, or beside the icon rail when collapsed. */
const accountMenuOpen = ref(false)
const dir = computed(() => LOCALES.find((item) => item.code === locale.value)?.dir ?? 'ltr')
const accountMenuSide = computed(() => {
  if (!props.collapsed) return 'top'
  return dir.value === 'rtl' ? 'left' : 'right'
})

const signingOut = ref(false)

async function signOut(): Promise<void> {
  if (signingOut.value) return
  signingOut.value = true
  try {
    await auth.logout()
    await router.replace({ name: 'login' })
  } finally {
    signingOut.value = false
  }
}

const rowClass =
  'relative flex h-11 w-full items-center gap-3 overflow-hidden rounded-xl px-2.5 text-sm font-medium whitespace-nowrap outline-none transition-colors duration-200 focus-visible:ring-3 focus-visible:ring-sidebar-ring/50'
const tooltipClass =
  'pointer-events-none absolute start-full top-1/2 z-50 ms-3 -translate-y-1/2 rounded-md bg-foreground px-2.5 py-1.5 text-xs font-medium whitespace-nowrap text-background opacity-0 shadow-md transition-opacity duration-150 group-hover/item:opacity-100 group-focus-within/item:opacity-100'
</script>

<template>
  <aside
    id="app-sidebar"
    :aria-label="t('nav.label')"
    class="flex h-full flex-col bg-sidebar text-sidebar-foreground"
  >
    <!-- Brand and open/close toggle -->
    <div
      class="flex h-16 shrink-0 items-center border-b border-sidebar-border px-4"
      :class="collapsed ? 'gap-0' : 'gap-2'"
    >
      <RouterLink
        :to="{ name: 'home' }"
        class="flex min-w-0 flex-1 items-center gap-2.5 overflow-hidden rounded-lg outline-none transition-opacity duration-200 focus-visible:ring-3 focus-visible:ring-sidebar-ring/50"
        :class="collapsed ? 'pointer-events-none opacity-0' : 'opacity-100'"
        :tabindex="collapsed ? -1 : undefined"
        :aria-hidden="collapsed || undefined"
      >
        <img :src="logoUrl" alt="" width="36" height="36" class="size-9 shrink-0" />
        <span class="truncate text-lg font-bold tracking-tight" dir="ltr">{{ t('app.name') }}</span>
      </RouterLink>

      <button
        type="button"
        class="flex size-10 shrink-0 items-center justify-center rounded-xl text-sidebar-foreground/80 outline-none transition-colors hover:bg-sidebar-accent hover:text-sidebar-foreground focus-visible:ring-3 focus-visible:ring-sidebar-ring/50"
        aria-controls="app-sidebar"
        :aria-expanded="open"
        :aria-label="open ? t('nav.closeSidebar') : t('nav.openSidebar')"
        @click="emit('toggle')"
      >
        <MenuToggleIcon :open="open" />
      </button>
    </div>

    <!-- Main links -->
    <nav class="flex-1 px-4 py-5" :class="collapsed ? 'overflow-visible' : 'overflow-y-auto'">
      <p
        class="mb-2 truncate px-2.5 text-[0.7rem] font-semibold tracking-wider text-muted-foreground uppercase transition-opacity duration-200"
        :class="collapsed ? 'opacity-0' : 'opacity-100'"
        aria-hidden="true"
      >
        {{ t('nav.menu') }}
      </p>

      <ul class="space-y-1">
        <li v-for="item in items" :key="item.to" class="group/item relative">
          <RouterLink
            :to="item.to"
            :class="[
              rowClass,
              isActive(item.to)
                ? 'bg-sidebar-primary text-sidebar-primary-foreground shadow-sm'
                : 'text-sidebar-foreground/70 hover:bg-sidebar-accent hover:text-sidebar-accent-foreground',
            ]"
            :aria-current="isActive(item.to) ? 'page' : undefined"
          >
            <span class="flex w-5 shrink-0 justify-center">
              <FontAwesomeIcon :icon="item.icon" class="size-4.5" />
            </span>
            <span
              class="transition-opacity duration-200"
              :class="collapsed ? 'opacity-0' : 'opacity-100'"
            >
              {{ t(item.label) }}
            </span>
          </RouterLink>
          <span v-if="collapsed" aria-hidden="true" :class="tooltipClass">{{ t(item.label) }}</span>
        </li>
      </ul>
    </nav>

    <!-- Language, user, sign out -->
    <div class="shrink-0 space-y-2 border-t border-sidebar-border p-4">
      <div
        class="grid transition-[grid-template-rows,opacity] duration-300 ease-in-out"
        :class="collapsed ? 'grid-rows-[0fr] opacity-0' : 'grid-rows-[1fr] opacity-100'"
        :inert="collapsed || undefined"
      >
        <div class="min-h-0 overflow-hidden">
          <div
            role="group"
            :aria-label="t('language.label')"
            class="mb-2 grid grid-cols-3 gap-1 rounded-xl bg-sidebar-accent p-1"
          >
            <button
              v-for="item in LOCALES"
              :key="item.code"
              type="button"
              :lang="item.code"
              :title="item.name"
              :aria-pressed="locale === item.code"
              class="h-8 cursor-pointer rounded-lg text-xs font-semibold outline-none transition-all duration-200 focus-visible:ring-3 focus-visible:ring-sidebar-ring/50"
              :class="
                locale === item.code
                  ? 'bg-background text-foreground shadow-sm'
                  : 'text-muted-foreground hover:text-foreground'
              "
              @click="setLocale(item.code)"
            >
              {{ item.code.toUpperCase() }}
            </button>
          </div>
        </div>
      </div>

      <div v-if="auth.user" class="group/item relative">
        <DropdownMenuRoot v-model:open="accountMenuOpen" :dir="dir" :modal="false">
          <DropdownMenuTrigger
            class="flex w-full cursor-pointer items-center gap-3 overflow-hidden rounded-xl text-start outline-none transition-colors duration-200 hover:bg-sidebar-accent focus-visible:ring-3 focus-visible:ring-sidebar-ring/50 data-[state=open]:bg-sidebar-accent"
          >
            <span
              class="flex size-10 shrink-0 items-center justify-center rounded-full bg-linear-to-br from-cyan-500 to-blue-600 text-sm font-semibold text-white shadow-sm"
              aria-hidden="true"
            >
              {{ initials }}
            </span>
            <span
              class="min-w-0 flex-1 transition-opacity duration-200"
              :class="collapsed ? 'opacity-0' : 'opacity-100'"
            >
              <span class="block truncate text-sm font-semibold">{{ auth.user.fullName }}</span>
              <span class="block truncate text-xs text-muted-foreground" dir="ltr">
                {{ auth.user.email }}
              </span>
            </span>
            <FontAwesomeIcon
              :icon="faChevronUp"
              class="me-2.5 size-3 shrink-0 text-muted-foreground transition-[rotate,opacity] duration-200"
              :class="[
                accountMenuOpen ? 'rotate-180' : '',
                collapsed ? 'opacity-0' : 'opacity-100',
              ]"
              aria-hidden="true"
            />
          </DropdownMenuTrigger>

          <DropdownMenuPortal>
            <DropdownMenuContent
              :side="accountMenuSide"
              :side-offset="8"
              :align="collapsed ? 'end' : 'start'"
              :dir="dir"
              class="z-50 min-w-56 rounded-xl bg-popover p-1.5 text-popover-foreground shadow-lg ring-1 ring-foreground/10 duration-150 data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=closed]:zoom-out-95 data-[state=open]:animate-in data-[state=open]:fade-in-0 data-[state=open]:zoom-in-95 data-[side=left]:slide-in-from-right-2 data-[side=right]:slide-in-from-left-2 data-[side=top]:slide-in-from-bottom-2"
              :style="collapsed ? undefined : { width: 'var(--reka-dropdown-menu-trigger-width)' }"
            >
              <DropdownMenuLabel class="px-2.5 py-2">
                <span class="block truncate text-sm font-semibold">{{ auth.user.fullName }}</span>
                <span class="block truncate text-xs font-normal text-muted-foreground" dir="ltr">
                  {{ auth.user.email }}
                </span>
              </DropdownMenuLabel>
              <DropdownMenuSeparator class="mx-1 my-1 h-px bg-border" />
              <DropdownMenuItem as-child>
                <RouterLink
                  to="/settings"
                  class="flex h-9 cursor-pointer items-center gap-2.5 rounded-lg px-2.5 text-sm outline-none select-none data-highlighted:bg-accent data-highlighted:text-accent-foreground"
                >
                  <FontAwesomeIcon :icon="faGear" class="size-4 text-muted-foreground" />
                  {{ t('common.settings') }}
                </RouterLink>
              </DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenuPortal>
        </DropdownMenuRoot>
        <span v-if="collapsed && !accountMenuOpen" aria-hidden="true" :class="tooltipClass">
          {{ auth.user.fullName }}
        </span>
      </div>

      <div class="group/item relative">
        <button
          type="button"
          :class="[
            rowClass,
            'cursor-pointer text-sidebar-foreground/70 hover:bg-destructive/10 hover:text-destructive disabled:cursor-default disabled:opacity-60',
          ]"
          :disabled="signingOut"
          @click="signOut"
        >
          <span class="flex w-5 shrink-0 justify-center">
            <Spinner v-if="signingOut" />
            <FontAwesomeIcon v-else :icon="faRightFromBracket" class="size-4.5 rtl:-scale-x-100" />
          </span>
          <span
            class="transition-opacity duration-200"
            :class="collapsed ? 'opacity-0' : 'opacity-100'"
          >
            {{ signingOut ? t('common.signingOut') : t('common.signOut') }}
          </span>
        </button>
        <span v-if="collapsed" aria-hidden="true" :class="tooltipClass">
          {{ t('common.signOut') }}
        </span>
      </div>
    </div>
  </aside>
</template>
