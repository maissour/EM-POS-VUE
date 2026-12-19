export type PaymentMethod = 'cash' | 'card' | 'credit'

/** Summary of a paid sale, shown in the confirmation dialog. */
export interface CompletedSale {
  ticketNumber: string
  total: number
  method: PaymentMethod
  received: number
  change: number
  client: string | null
}
