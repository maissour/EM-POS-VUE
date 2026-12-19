/** Mirrors Service.DTOs.UserListItemDto from the .NET backend (GET /api/users, GET/PUT /api/users/{id}). */
export interface UserListItemDto {
  id: number
  fullName: string
  email: string
  phoneNumber: string | null
  /** National identity card number (NIN), or null. */
  nationalIdentityNumber: string | null
  /** Role codes, highest first (SUPERADMIN, ADMIN, USER). */
  roles: string[]
}

/** Mirrors Service.DTOs.UpdateUserRequest (body of PUT /api/users/{id}). */
export interface UpdateUserRequest {
  fullName: string
  email: string
  phoneNumber: string | null
  /** 18 digits, or null to remove it. */
  nationalIdentityNumber: string | null
  /** SUPERADMIN, ADMIN or USER: the user's only role. */
  role: string
}
