import type { SaleDto } from '@/types/sale'

/** Where a repair stands. waiting, inProgress and ready are open; delivered and cancelled are closed. */
export type ServiceStatus = 'waiting' | 'inProgress' | 'ready' | 'delivered' | 'cancelled'

/** The statuses an open repair can be moved to by hand (delivering and cancelling have their own actions). */
export type OpenServiceStatus = 'waiting' | 'inProgress' | 'ready'

/** Mirrors Service.DTOs.ServiceTicketDto (GET /api/services/tickets). */
export interface ServiceTicketDto {
  id: number
  /** e.g. "S-0012". */
  number: string
  /** Null for a walk-in customer. */
  clientId: number | null
  customerName: string
  customerPhone: string
  device: string
  problem: string
  notes: string | null
  /** Agreed price; 0 while not quoted. */
  price: number
  deposit: number
  /** Still to pay at pickup (0 once closed). */
  due: number
  status: ServiceStatus
  /** UTC, ISO 8601 (like every date here). */
  createdAt: string
  updatedAt: string | null
  readyAt: string | null
  deliveredAt: string | null
  cancelledAt: string | null
  /** How the rest was paid at pickup; null until delivered. */
  paymentMethod: 'cash' | 'card' | null
  paidAtPickup: number
  receivedByName: string
  deliveredByName: string | null
}

/** Mirrors Service.DTOs.SaveServiceTicketRequest (POST and PUT /api/services/tickets). */
export interface SaveServiceTicketRequest {
  /** A registered client (their name and phone are used), or null for a walk-in customer. */
  clientId: number | null
  customerName: string | null
  customerPhone: string | null
  device: string
  problem: string
  notes: string | null
  price: number
  deposit: number
}

/** Mirrors Service.DTOs.TillDto (GET /api/services/till). */
export interface TillDto {
  /** The store's day, e.g. "2026-12-08". */
  today: string
  /** The ticket number the next sale will probably get (1, 2, 3...). */
  nextTicket: number
  /** Completed sales of today. */
  todayTickets: number
  todayTotal: number
  /** Repairs waiting, in progress or ready. */
  openServices: number
  /** Repairs ready for pickup. */
  readyServices: number
}

/** Mirrors Service.DTOs.CheckoutDto (POST /api/services/checkout). */
export interface CheckoutDto {
  sale: SaleDto
  till: TillDto
}

/** A repair ticket as the pages use it: dates as Date. */
export interface ServiceTicket extends Omit<
  ServiceTicketDto,
  'createdAt' | 'updatedAt' | 'readyAt' | 'deliveredAt' | 'cancelledAt'
> {
  createdAt: Date
  updatedAt: Date | null
  readyAt: Date | null
  deliveredAt: Date | null
  cancelledAt: Date | null
}
