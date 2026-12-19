import type { PaymentMethod } from '@/types/pos'

/** Mirrors Service.DTOs.SaleDto from the .NET backend (GET /api/sales). */
export interface SaleDto {
  id: number
  /** Ticket number of the day (1, 2, 3...), shown as T-0001. */
  ticketNumber: number
  /** The store's day of the sale, e.g. "2026-12-08". */
  businessDay: string
  /** UTC, ISO 8601. */
  createdAt: string
  /** Null for a walk-in customer. */
  clientId: number | null
  clientName: string | null
  cashierId: number
  cashierName: string
  paymentMethod: PaymentMethod
  status: 'completed' | 'refunded'
  refundedAt: string | null
  totalAmount: number
  /** Cash handed over (cash sales); the total otherwise. */
  receivedAmount: number
  lines: SaleLineDto[]
}

/** Mirrors Service.DTOs.SaleLineDto. */
export interface SaleLineDto {
  productId: number
  productName: string
  barCode: string | null
  sellPrice: number
  quantity: number
  total: number
}

/** Mirrors Service.DTOs.CreateSaleRequest (body of POST /api/sales). */
export interface CreateSaleRequest {
  /** Null for a walk-in customer; required for a credit sale. */
  clientId: number | null
  paymentMethod: PaymentMethod
  /** Cash handed over (cash sales; null = the exact amount). */
  received: number | null
  lines: { productId: number; quantity: number; sellPrice: number }[]
}

/** Mirrors Service.DTOs.ClientAccountEntryDto (GET /api/sales/client-entries). */
export interface ClientAccountEntryDto {
  /** Unique among entries: "sale-12" or "payment-3". */
  key: string
  clientId: number
  kind: 'sale' | 'payment'
  amount: number
  /** UTC, ISO 8601. */
  date: string
  /** The sale's ticket (T-0012), or null for a payment. */
  reference: string | null
}
