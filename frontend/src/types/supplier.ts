/** Mirrors Service.DTOs.SupplierDto from the .NET backend (GET /api/suppliers). */
export interface SupplierDto {
  id: number
  name: string
  phone: string
  contactName: string | null
  /** Empty when unknown. */
  email: string
  /** Empty when unknown. */
  address: string
  /** Trade register number (RC), or empty. */
  registrationNumber: string
  /** NIF: 15 digits, or empty. */
  taxNumber: string
  /** NIS: 15 digits, or empty. */
  statisticalIdentificationNumber: string
  /** Product categories the supplier delivers, e.g. ["dairy"]. */
  categories: string[]
  /** Days to pay after a delivery; 0 = paid on delivery. */
  paymentTermDays: number
  /** Usual number of days between two deliveries. */
  deliveryEveryDays: number
  notes: string | null
  isActive: boolean
  /** UTC, ISO 8601. */
  createdAt: string
  updatedAt: string | null
}

/** Mirrors Service.DTOs.SaveSupplierRequest (body of POST /api/suppliers and PUT /api/suppliers/{id}). */
export interface SaveSupplierRequest {
  name: string
  /** 9 or 10 digits; spaces, dots and dashes are allowed. Unique among suppliers (409 otherwise). */
  phone: string
  contactName: string | null
  email: string | null
  address: string | null
  registrationNumber: string | null
  taxNumber: string | null
  statisticalIdentificationNumber: string | null
  categories: string[]
  paymentTermDays: number
  deliveryEveryDays: number
  notes: string | null
  isActive: boolean
}
