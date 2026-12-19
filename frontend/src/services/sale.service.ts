import { request } from '@/lib/api/http'
import type { ClientAccountEntryDto, CreateSaleRequest, SaleDto } from '@/types/sale'

/** Endpoints of Presentation/Controllers/SalesController.cs in the .NET backend (signed-in users). */
export const saleService = {
  /** GET /api/sales?from=: sales made since `from` (all when null), newest first. */
  list(from: Date | null, signal?: AbortSignal): Promise<SaleDto[]> {
    const query = from ? `?from=${encodeURIComponent(from.toISOString())}` : ''
    return request<SaleDto[]>(`/api/sales${query}`, { auth: true, signal })
  },

  /**
   * POST /api/sales: a sale paid at the till; the signed-in user is the cashier. 201 with the sale and
   * its ticket number. 400 for cash below the total or a credit sale not allowed, 404 for an unknown
   * client or product.
   */
  create(data: CreateSaleRequest, signal?: AbortSignal): Promise<SaleDto> {
    return request<SaleDto>('/api/sales', { method: 'POST', body: data, auth: true, signal })
  },

  /** POST /api/sales/{id}/refund: the units go back into stock. 409 when already refunded. */
  refund(id: number, signal?: AbortSignal): Promise<SaleDto> {
    return request<SaleDto>(`/api/sales/${id}/refund`, { method: 'POST', auth: true, signal })
  },

  /** GET /api/sales/client-entries: every client's credit sales and payments, oldest first. */
  clientEntries(signal?: AbortSignal): Promise<ClientAccountEntryDto[]> {
    return request<ClientAccountEntryDto[]>('/api/sales/client-entries', { auth: true, signal })
  },

  /** POST /api/sales/client-payments: a client pays against their account. 400 when more than they owe. */
  payClient(
    clientId: number,
    amount: number,
    signal?: AbortSignal,
  ): Promise<ClientAccountEntryDto> {
    return request<ClientAccountEntryDto>('/api/sales/client-payments', {
      method: 'POST',
      body: { clientId, amount },
      auth: true,
      signal,
    })
  },
}
