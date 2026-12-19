<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, RouterView, useRoute } from 'vue-router'
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core'
import { faKey, faUserPen, faUserPlus, faUsers } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import { useAuthStore } from '@/stores/auth'
import { MANAGER_ROLES, SUPER_ADMIN_ROLES } from '@/types/auth'

/**
 * Shell of the /settings pages (signed-in users only): title, section tabs, then the page.
 * The brand, user and sign out are in the app sidebar (AppLayout).
 */
const route = useRoute()
const { t } = useI18n()
const auth = useAuthStore()

interface Section {
  name: string
  label: string
  icon: IconDefinition
  /** Only users with one of these roles see the tab (the router enforces the same roles). */
  roles?: readonly string[]
  /** Shown only while it is open (Edit user is opened from a row of Users, for one user). */
  onlyWhenOpen?: boolean
}

const allSections: Section[] = [
  { name: 'settings-users', label: 'settings.users.tab', icon: faUsers, roles: SUPER_ADMIN_ROLES },
  {
    name: 'settings-edit-user',
    label: 'settings.editUser.tab',
    icon: faUserPen,
    roles: SUPER_ADMIN_ROLES,
    onlyWhenOpen: true,
  },
  {
    name: 'settings-create-user',
    label: 'settings.createUser.tab',
    icon: faUserPlus,
    roles: MANAGER_ROLES,
  },
  { name: 'settings-reset-password', label: 'settings.resetPassword.tab', icon: faKey },
]

const sections = computed(() =>
  allSections
    .filter(
      (section) =>
        (!section.roles || auth.hasAnyRole(section.roles)) &&
        (!section.onlyWhenOpen || route.name === section.name),
    )
    // The open tab links to itself as it is (Edit user keeps its user id).
    .map((section) => ({
      ...section,
      to: route.name === section.name ? route.fullPath : { name: section.name },
    })),
)
</script>

<template>
  <!-- Full width like the other pages; content starts on the reading side (left in EN/FR, right in AR). -->
  <main class="flex-1 bg-muted/30">
    <div class="space-y-6 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
      <header class="space-y-1">
        <h1 class="text-2xl font-semibold tracking-tight">{{ t('settings.title') }}</h1>
        <p class="text-sm text-muted-foreground">{{ t('settings.subtitle') }}</p>
      </header>

      <nav
        :aria-label="t('settings.sectionsLabel')"
        class="flex overflow-x-auto shadow-[inset_0_-1px_0_var(--border)]"
      >
        <RouterLink
          v-for="section in sections"
          :key="section.name"
          :to="section.to"
          :aria-current="route.name === section.name ? 'page' : undefined"
          class="flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-medium whitespace-nowrap outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:ring-inset"
          :class="
            route.name === section.name
              ? 'border-primary text-foreground'
              : 'border-transparent text-muted-foreground hover:border-border hover:text-foreground'
          "
        >
          <FontAwesomeIcon :icon="section.icon" class="size-3.5" />
          {{ t(section.label) }}
        </RouterLink>
      </nav>

      <RouterView />
    </div>
  </main>
</template>
