import { request } from '@/lib/api/http'
import type { SaveSupplierRequest, SupplierDto } from '@/types/supplier'

/** Endpoints of Presentation/Controllers/SupplierController.cs in the .NET backend (signed-in users). */
export const supplierService = {
  /** GET /api/suppliers: every supplier, active ones first, then by name. */
  list(signal?: AbortSignal): Promise<SupplierDto[]> {
    return request<SupplierDto[]>('/api/suppliers', { auth: true, signal })
  },

  /** GET /api/suppliers/{id}: 404 when there is no such supplier. */
  get(id: number, signal?: AbortSignal): Promise<SupplierDto> {
    return request<SupplierDto>(`/api/suppliers/${id}`, { auth: true, signal })
  },

  /** POST /api/suppliers: 201 with the new supplier, 400 on bad data, 409 when the phone is already used. */
  create(data: SaveSupplierRequest, signal?: AbortSignal): Promise<SupplierDto> {
    return request<SupplierDto>('/api/suppliers', {
      method: 'POST',
      body: data,
      auth: true,
      signal,
    })
  },

  /** PUT /api/suppliers/{id}: replaces every field. 400, 404, or 409 when the phone is already used. */
  update(id: number, data: SaveSupplierRequest, signal?: AbortSignal): Promise<SupplierDto> {
    return request<SupplierDto>(`/api/suppliers/${id}`, {
      method: 'PUT',
      body: data,
      auth: true,
      signal,
    })
  },
}
