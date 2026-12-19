import { request } from '@/lib/api/http'
import type { CreateSaleRequest } from '@/types/sale'
import type {
  CheckoutDto,
  OpenServiceStatus,
  SaveServiceTicketRequest,
  ServiceTicketDto,
  TillDto,
} from '@/types/service'

/**
 * Endpoints of Presentation/Controllers/ServicesController.cs in the .NET backend (signed-in users):
 * the till of the Service page and the repair tickets.
 */
export const servicesService = {
  /** GET /api/services/till: next ticket number, today's sales, open repairs. Zeros at first. */
  till(signal?: AbortSignal): Promise<TillDto> {
    return request<TillDto>('/api/services/till', { auth: true, signal })
  },

  /**
   * POST /api/services/checkout: a sale paid at the till (same rules as POST /api/sales), returned with
   * the till's figures after it. 400 for cash below the total or a credit sale not allowed, 404 for an
   * unknown client or product.
   */
  checkout(data: CreateSaleRequest, signal?: AbortSignal): Promise<CheckoutDto> {
    return request<CheckoutDto>('/api/services/checkout', {
      method: 'POST',
      body: data,
      auth: true,
      signal,
    })
  },

  /** GET /api/services/tickets: every repair, newest first. */
  tickets(signal?: AbortSignal): Promise<ServiceTicketDto[]> {
    return request<ServiceTicketDto[]>('/api/services/tickets', { auth: true, signal })
  },

  /** POST /api/services/tickets: a device left at the store (a waiting repair). 404 for an unknown client. */
  create(data: SaveServiceTicketRequest, signal?: AbortSignal): Promise<ServiceTicketDto> {
    return request<ServiceTicketDto>('/api/services/tickets', {
      method: 'POST',
      body: data,
      auth: true,
      signal,
    })
  },

  /** PUT /api/services/tickets/{id}: changes an open repair. 409 once delivered or cancelled. */
  update(
    id: number,
    data: SaveServiceTicketRequest,
    signal?: AbortSignal,
  ): Promise<ServiceTicketDto> {
    return request<ServiceTicketDto>(`/api/services/tickets/${id}`, {
      method: 'PUT',
      body: data,
      auth: true,
      signal,
    })
  },

  /** POST /api/services/tickets/{id}/status: waiting, inProgress or ready. 409 once closed. */
  setStatus(
    id: number,
    status: OpenServiceStatus,
    signal?: AbortSignal,
  ): Promise<ServiceTicketDto> {
    return request<ServiceTicketDto>(`/api/services/tickets/${id}/status`, {
      method: 'POST',
      body: { status },
      auth: true,
      signal,
    })
  },

  /**
   * POST /api/services/tickets/{id}/deliver: picked up, the rest is paid. 400 for cash below what is
   * due; 409 once closed.
   */
  deliver(
    id: number,
    paymentMethod: 'cash' | 'card',
    received: number | null,
    signal?: AbortSignal,
  ): Promise<ServiceTicketDto> {
    return request<ServiceTicketDto>(`/api/services/tickets/${id}/deliver`, {
      method: 'POST',
      body: { paymentMethod, received },
      auth: true,
      signal,
    })
  },

  /** POST /api/services/tickets/{id}/cancel: given back unrepaired, deposit returned. 409 once closed. */
  cancel(id: number, signal?: AbortSignal): Promise<ServiceTicketDto> {
    return request<ServiceTicketDto>(`/api/services/tickets/${id}/cancel`, {
      method: 'POST',
      auth: true,
      signal,
    })
  },
}
