import { ref } from 'vue'
import { defineStore } from 'pinia'

import { usersService } from '@/services/users.service'
import type { UpdateUserRequest, UserListItemDto } from '@/types/user'

/** The shop's user accounts (Settings > Users and Edit user), from /api/users (SUPERADMIN only). */
export const useUsersStore = defineStore('users', () => {
  const users = ref<UserListItemDto[]>([])
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the users once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    pending = usersService
      .list()
      .then((list) => {
        users.value = list
        state.value = 'ready'
        loadError.value = null
      })
      .catch((error: unknown) => {
        loadError.value = error
        if (state.value !== 'ready') state.value = 'error'
      })
      .finally(() => {
        pending = null
      })
    return pending
  }

  function find(id: number): UserListItemDto | undefined {
    return users.value.find((user) => user.id === id)
  }

  /** Saves the user (throws the API error) and puts the result in the list. */
  async function update(
    id: number,
    data: UpdateUserRequest,
    signal?: AbortSignal,
  ): Promise<UserListItemDto> {
    const saved = await usersService.update(id, data, signal)
    put(saved)
    return saved
  }

  /** Puts a user from the API in the list (replacing the old copy), kept sorted by name. */
  function put(user: UserListItemDto): void {
    users.value = [...users.value.filter((u) => u.id !== user.id), user].sort(
      (a, b) => a.fullName.localeCompare(b.fullName) || a.id - b.id,
    )
  }

  return { users, state, loadError, load, find, update, put }
})
