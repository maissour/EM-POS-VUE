import { request } from '@/lib/api/http'
import type { ClientDto, SaveClientRequest } from '@/types/client'

/** Endpoints of Presentation/Controllers/ClientController.cs in the .NET backend (signed-in users). */
export const clientService = {
  /** GET /api/clients: every client, by name. */
  list(signal?: AbortSignal): Promise<ClientDto[]> {
    return request<ClientDto[]>('/api/clients', { auth: true, signal })
  },

  /** GET /api/clients/{id}: 404 when there is no such client. */
  get(id: number, signal?: AbortSignal): Promise<ClientDto> {
    return request<ClientDto>(`/api/clients/${id}`, { auth: true, signal })
  },

  /** POST /api/clients: 201 with the new client, 400 on bad data, 409 when the phone is already used. */
  create(data: SaveClientRequest, signal?: AbortSignal): Promise<ClientDto> {
    return request<ClientDto>('/api/clients', {
      method: 'POST',
      body: data,
      auth: true,
      signal,
    })
  },

  /** PUT /api/clients/{id}: replaces every field. 400, 404, or 409 when the phone is already used. */
  update(id: number, data: SaveClientRequest, signal?: AbortSignal): Promise<ClientDto> {
    return request<ClientDto>(`/api/clients/${id}`, {
      method: 'PUT',
      body: data,
      auth: true,
      signal,
    })
  },
}
