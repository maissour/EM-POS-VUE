import { request } from '@/lib/api/http'
import type { UpdateUserRequest, UserListItemDto } from '@/types/user'

/** Endpoints of Presentation/Controllers/UsersController.cs in the .NET backend (SUPERADMIN only: 403 otherwise). */
export const usersService = {
  /** GET /api/users: every user with their roles, by name. */
  list(signal?: AbortSignal): Promise<UserListItemDto[]> {
    return request<UserListItemDto[]>('/api/users', { auth: true, signal })
  },

  /** GET /api/users/{id}: 404 when there is no such user. */
  get(id: number, signal?: AbortSignal): Promise<UserListItemDto> {
    return request<UserListItemDto>(`/api/users/${id}`, { auth: true, signal })
  },

  /**
   * PUT /api/users/{id}: replaces the details and the role. 400 on bad data; 404; 409 with
   * errors.Email, errors.NationalIdentityNumber or errors.Role (last super admin).
   */
  update(id: number, data: UpdateUserRequest, signal?: AbortSignal): Promise<UserListItemDto> {
    return request<UserListItemDto>(`/api/users/${id}`, {
      method: 'PUT',
      body: data,
      auth: true,
      signal,
    })
  },
}
