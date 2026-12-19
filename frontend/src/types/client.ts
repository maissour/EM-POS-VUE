/** Mirrors Service.DTOs.ClientDto from the .NET backend (GET /api/clients). */
export interface ClientDto {
  id: number
  name: string
  phone: string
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
  /** Most the client may owe, in DZD; 0 = no credit. */
  creditLimit: number
  notes: string | null
  /** UTC, ISO 8601. */
  createdAt: string
  updatedAt: string | null
}

/** Mirrors Service.DTOs.SaveClientRequest (body of POST /api/clients and PUT /api/clients/{id}). */
export interface SaveClientRequest {
  name: string
  /** 9 or 10 digits; spaces, dots and dashes are allowed. Unique among clients (409 otherwise). */
  phone: string
  email: string | null
  address: string | null
  registrationNumber: string | null
  taxNumber: string | null
  statisticalIdentificationNumber: string | null
  creditLimit: number
  notes: string | null
}
