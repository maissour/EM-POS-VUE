<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRouter } from 'vue-router'
import {
  faMagnifyingGlass,
  faRotateRight,
  faSpinner,
  faTriangleExclamation,
  faUserPlus,
  faUsers,
  faXmark,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import UsersGrid, { type UserRow } from '@/components/settings/UsersGrid.vue'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { describeCommonError } from '@/lib/api/describeError'
import { useAuthStore } from '@/stores/auth'
import { useUsersStore } from '@/stores/users'
import { ROLES } from '@/types/auth'

/**
 * Settings > Users (SuperAdmin): every account of the shop, from GET /api/users.
 * The Edit button of a row opens Settings > Edit user for that account.
 */
const { t } = useI18n()
const store = useUsersStore()
const auth = useAuthStore()
const router = useRouter()

function editUser(id: number): void {
  router.push({ name: 'settings-edit-user', params: { id } })
}

// Always fresh when the tab opens (an account may have just been created); shown data stays meanwhile.
onMounted(() => store.load(true))

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('settings.users.loadFailedTitle')) ?? {
        title: t('settings.users.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const rows = computed<UserRow[]>(() =>
  store.users.map((user) => ({
    id: user.id,
    fullName: user.fullName,
    email: user.email,
    phone: user.phoneNumber ?? '',
    nin: user.nationalIdentityNumber ?? '',
    role: user.roles[0] ?? ROLES.user,
  })),
)

// Filters.
const search = ref('')
const role = ref<string>('all')
const roleOptions = [ROLES.superAdmin, ROLES.admin, ROLES.user]

const filtersActive = computed(() => search.value.trim() !== '' || role.value !== 'all')

function resetFilters(): void {
  search.value = ''
  role.value = 'all'
}

const filtered = computed(() => {
  const query = search.value.trim().toLowerCase()
  const digits = query.replace(/\D/g, '')
  return rows.value.filter(
    (row) =>
      (role.value === 'all' || row.role === role.value) &&
      (!query ||
        row.fullName.toLowerCase().includes(query) ||
        row.email.includes(query) ||
        (digits.length >= 2 &&
          (row.phone.replace(/\D/g, '').includes(digits) || row.nin.includes(digits)))),
  )
})

// The grid keeps its page and sort while it lives: a new list starts it again on page 1.
const gridKey = computed(() => [search.value, role.value, store.users.length].join('|'))
</script>

<template>
  <Card class="gap-6 py-6 shadow-sm">
    <CardHeader class="px-6">
      <CardTitle class="text-xl font-semibold tracking-tight">{{
        t('settings.users.title')
      }}</CardTitle>
      <CardDescription>{{ t('settings.users.description') }}</CardDescription>
    </CardHeader>

    <CardContent class="space-y-4 px-6">
      <div class="flex flex-wrap items-center gap-3">
        <div class="relative min-w-60 flex-1 sm:max-w-sm">
          <FontAwesomeIcon
            :icon="faMagnifyingGlass"
            class="pointer-events-none absolute start-3 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground"
          />
          <input
            v-model="search"
            type="search"
            :aria-label="t('settings.users.searchLabel')"
            :placeholder="t('settings.users.search')"
            class="h-9 w-full rounded-lg border bg-background ps-9 pe-3 text-sm outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50"
          />
        </div>

        <Select v-model="role">
          <SelectTrigger
            class="h-9 w-44 cursor-pointer"
            :aria-label="t('settings.users.columns.role')"
          >
            <SelectValue>{{
              role === 'all' ? t('settings.users.allRoles') : t(`roles.${role}`)
            }}</SelectValue>
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">{{ t('settings.users.allRoles') }}</SelectItem>
            <SelectItem v-for="key in roleOptions" :key="key" :value="key">
              {{ t(`roles.${key}`) }}
            </SelectItem>
          </SelectContent>
        </Select>

        <button
          v-if="filtersActive"
          type="button"
          class="flex h-9 cursor-pointer items-center gap-1.5 rounded-lg px-3 text-sm text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="resetFilters"
        >
          <FontAwesomeIcon :icon="faXmark" class="size-3" />
          {{ t('settings.users.reset') }}
        </button>

        <p class="ms-auto text-sm text-muted-foreground" aria-live="polite">
          {{ t('settings.users.count', filtered.length) }}
        </p>
      </div>

      <p
        v-if="store.state === 'loading' || store.state === 'idle'"
        role="status"
        class="flex items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-sm text-muted-foreground"
      >
        <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
        {{ t('settings.users.loading') }}
      </p>
      <div
        v-else-if="loadError"
        role="alert"
        class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed border-destructive/40 p-10 text-center"
      >
        <span
          class="flex size-12 items-center justify-center rounded-2xl bg-destructive/10 text-destructive"
          aria-hidden="true"
        >
          <FontAwesomeIcon :icon="faTriangleExclamation" class="size-5" />
        </span>
        <p class="font-medium">{{ loadError.title }}</p>
        <p class="max-w-sm text-sm text-muted-foreground">{{ loadError.message }}</p>
        <button
          type="button"
          class="mt-1 flex h-9 cursor-pointer items-center gap-2 rounded-lg border bg-card px-4 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="store.load(true)"
        >
          <FontAwesomeIcon :icon="faRotateRight" class="size-3.5" />
          {{ t('settings.users.retry') }}
        </button>
      </div>
      <UsersGrid
        v-else-if="filtered.length"
        :key="gridKey"
        :rows="filtered"
        :current-user-id="auth.user?.id ?? null"
        @edit="editUser"
      />
      <div
        v-else
        class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed p-10 text-center"
      >
        <span
          class="flex size-12 items-center justify-center rounded-2xl bg-muted text-muted-foreground"
          aria-hidden="true"
        >
          <FontAwesomeIcon :icon="faUsers" class="size-5" />
        </span>
        <p class="font-medium">{{ t('settings.users.emptyTitle') }}</p>
        <p class="max-w-xs text-sm text-muted-foreground">{{ t('settings.users.emptyText') }}</p>
        <RouterLink
          v-if="!filtersActive"
          :to="{ name: 'settings-create-user' }"
          class="mt-1 flex h-9 items-center gap-2 rounded-lg bg-primary px-4 text-sm font-semibold text-primary-foreground outline-none transition-colors hover:bg-primary/90 focus-visible:ring-3 focus-visible:ring-ring/50"
        >
          <FontAwesomeIcon :icon="faUserPlus" class="size-3.5" />
          {{ t('settings.createUser.tab') }}
        </RouterLink>
      </div>
    </CardContent>
  </Card>
</template>
