import { request } from '@/lib/api/http'
import type { CreatePurchaseRequest, PurchaseDto } from '@/types/purchase'

/** Endpoints of Presentation/Controllers/PurchasesController.cs in the .NET backend (signed-in users). */
export const purchaseService = {
  /** GET /api/purchases: every purchase with its lines, newest first. */
  list(signal?: AbortSignal): Promise<PurchaseDto[]> {
    return request<PurchaseDto[]>('/api/purchases', { auth: true, signal })
  },

  /** GET /api/purchases/{id}: 404 when there is no such purchase. */
  get(id: number, signal?: AbortSignal): Promise<PurchaseDto> {
    return request<PurchaseDto>(`/api/purchases/${id}`, { auth: true, signal })
  },

  /**
   * POST /api/purchases: 201 with the new purchase. Goods received go into stock. 400 on bad data
   * (inactive supplier, order without a day, more paid than the total), 404 for an unknown supplier or product.
   */
  create(data: CreatePurchaseRequest, signal?: AbortSignal): Promise<PurchaseDto> {
    return request<PurchaseDto>('/api/purchases', {
      method: 'POST',
      body: data,
      auth: true,
      signal,
    })
  },

  /** POST /api/purchases/{id}/receive: the order's goods go into stock. 409 when it is not an open order. */
  receive(id: number, signal?: AbortSignal): Promise<PurchaseDto> {
    return request<PurchaseDto>(`/api/purchases/${id}/receive`, {
      method: 'POST',
      auth: true,
      signal,
    })
  },

  /** POST /api/purchases/{id}/cancel: 409 when it is not an open order or something was paid on it. */
  cancel(id: number, signal?: AbortSignal): Promise<PurchaseDto> {
    return request<PurchaseDto>(`/api/purchases/${id}/cancel`, {
      method: 'POST',
      auth: true,
      signal,
    })
  },

  /** POST /api/purchases/{id}/payments: 400 when more than what is left to pay, 409 when cancelled. */
  pay(id: number, amount: number, signal?: AbortSignal): Promise<PurchaseDto> {
    return request<PurchaseDto>(`/api/purchases/${id}/payments`, {
      method: 'POST',
      body: { amount },
      auth: true,
      signal,
    })
  },

  /**
   * POST /api/purchases/supplier-payments: settles the supplier's received purchases, the oldest due
   * first. Returns the purchases it changed; 400 when more than what is owed.
   */
  paySupplier(supplierId: number, amount: number, signal?: AbortSignal): Promise<PurchaseDto[]> {
    return request<PurchaseDto[]>('/api/purchases/supplier-payments', {
      method: 'POST',
      body: { supplierId, amount },
      auth: true,
      signal,
    })
  },
}
