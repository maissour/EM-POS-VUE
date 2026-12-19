/** Mirrors Service.DTOs.PurchaseDto from the .NET backend (GET /api/purchases). */
export interface PurchaseDto {
  id: number
  /** The store's own purchase number (1, 2, 3...), shown as PO-0001. */
  invoiceNumber: number
  supplierId: number
  /** The supplier's name when the purchase was made. */
  supplierName: string
  supplierPhone: string
  /** The supplier's invoice or delivery note number, or null. */
  reference: string | null
  status: 'ordered' | 'received' | 'cancelled'
  paymentState: 'unpaid' | 'partiallyPaid' | 'paid'
  /** UTC, ISO 8601: when the purchase was made. */
  orderedAt: string
  expectedAt: string | null
  receivedAt: string | null
  /** Last day to pay; null when paid on delivery or not received yet. */
  dueDate: string | null
  totalAmount: number
  paidAmount: number
  lines: PurchaseLineDto[]
}

/** Mirrors Service.DTOs.PurchaseLineDto. */
export interface PurchaseLineDto {
  productId: number
  productName: string
  barCode: string | null
  /** Unit cost paid to the supplier. */
  purchasePrice: number
  quantity: number
  total: number
}

/** Mirrors Service.DTOs.CreatePurchaseRequest (body of POST /api/purchases). */
export interface CreatePurchaseRequest {
  supplierId: number
  reference: string | null
  /** true: the goods are here and go into stock; false: an order delivered on expectedAt. */
  received: boolean
  /** ISO 8601; required for an order. */
  expectedAt: string | null
  /** Paid now: 0 to the total. */
  paid: number
  lines: { productId: number; quantity: number; purchasePrice: number }[]
}
