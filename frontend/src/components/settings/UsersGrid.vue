<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { GridTable, type GridColumn } from 'gridvuejs'
import { faPen } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import '@/assets/gridvuejs-theme.css'
import { ROLES } from '@/types/auth'

export interface UserRow {
  id: number
  fullName: string
  email: string
  /** Empty when unknown (sorts last). */
  phone: string
  /** Empty when unknown (sorts last). */
  nin: string
  /** Highest role code (SUPERADMIN, ADMIN or USER). */
  role: string
}

/**
 * User accounts in a gridvuejs table (10 per page, sortable by clicking a header).
 * Each row has an Edit button (emits edit with the user's id).
 */
defineProps<{ rows: UserRow[]; currentUserId: number | null }>()
const emit = defineEmits<{ edit: [id: number] }>()

const { t, te, locale } = useI18n()

// gridvuejs reads its columns once, when it mounts: the grid is re-created (:key) on a language change.
const columns = computed<GridColumn[]>(() => [
  { field: 'fullName', title: t('settings.users.columns.fullName') },
  { field: 'email', title: t('settings.users.columns.email') },
  { field: 'phone', title: t('settings.users.columns.phone') },
  { field: 'nin', title: t('settings.users.columns.nin') },
  { field: 'role', title: t('settings.users.columns.role') },
  { field: 'actions', title: t('settings.users.columns.actions') },
])

function roleLabel(code: string): string {
  return te(`roles.${code}`) ? t(`roles.${code}`) : code
}

const roleClass: Record<string, string> = {
  [ROLES.superAdmin]: 'bg-violet-50 text-violet-800 ring-violet-600/20',
  [ROLES.admin]: 'bg-sky-50 text-sky-800 ring-sky-600/20',
}
</script>

<template>
  <div class="app-grid">
    <GridTable :key="locale" :columns="columns" :data-items="rows" row-id="id">
      <template #cell-fullName="{ row }">
        <span class="flex min-w-44 items-center gap-2 font-medium">
          {{ row.fullName }}
          <span
            v-if="row.id === currentUserId"
            class="rounded-md bg-muted px-1.5 py-0.5 text-xs font-medium text-muted-foreground"
          >
            {{ t('settings.users.you') }}
          </span>
        </span>
      </template>

      <template #cell-email="{ row }">
        <span dir="ltr" class="whitespace-nowrap">{{ row.email }}</span>
      </template>

      <template #cell-phone="{ row }">
        <span v-if="row.phone" dir="ltr" class="whitespace-nowrap tabular-nums">{{
          row.phone
        }}</span>
        <span v-else class="text-muted-foreground">—</span>
      </template>

      <template #cell-nin="{ row }">
        <span v-if="row.nin" dir="ltr" class="whitespace-nowrap tabular-nums">{{ row.nin }}</span>
        <span v-else class="text-muted-foreground">—</span>
      </template>

      <template #cell-role="{ row }">
        <span
          class="inline-flex rounded-md px-1.5 py-0.5 text-xs font-medium whitespace-nowrap ring-1 ring-inset"
          :class="roleClass[row.role] ?? 'bg-muted text-muted-foreground ring-border'"
        >
          {{ roleLabel(row.role) }}
        </span>
      </template>

      <template #cell-actions="{ row }">
        <button
          type="button"
          class="flex h-8 cursor-pointer items-center gap-1.5 rounded-lg border bg-card px-3 text-xs font-medium whitespace-nowrap outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          :aria-label="t('settings.users.editLabel', { name: row.fullName })"
          @click.stop="emit('edit', row.id)"
        >
          <FontAwesomeIcon :icon="faPen" class="size-3" />
          {{ t('settings.users.edit') }}
        </button>
      </template>
    </GridTable>
  </div>
</template>
