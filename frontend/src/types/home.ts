import type { OpenServiceStatus } from '@/types/service'

/** Shapes of Presentation/Controllers/HomeController.cs (GET /api/home) in the .NET backend. */

export interface DayFiguresDto {
  sales: number
  tickets: number
  grossProfit: number
}

export interface DaySalesDto {
  /** The store's day, e.g. "2026-12-08". */
  date: string
  total: number
  tickets: number
}

export interface LowStockDto {
  productId: number
  name: string
  /** The store's reference, or the barcode; empty when neither. */
  code: string
  stock: number
  minStock: number
}

export interface TopProductDto {
  productId: number
  name: string
  quantity: number
}

export interface ClientDebtDto {
  clientId: number
  name: string
  amount: number
  /** UTC ISO date of the oldest credit sale not yet paid off. */
  since: string
}

export interface RecentSaleDto {
  id: number
  /** e.g. "T-0012". */
  ticket: string
  /** UTC ISO date. */
  createdAt: string
  /** Null for a walk-in customer. */
  clientName: string | null
  items: number
  total: number
  paymentMethod: 'cash' | 'card' | 'credit'
}

export interface HomeDto {
  today: string
  todayFigures: DayFiguresDto
  yesterdayFigures: DayFiguresDto
  /** The last 7 days, oldest first, today last. */
  week: DaySalesDto[]
  lowStock: LowStockDto[]
  lowStockCount: number
  topProducts: TopProductDto[]
  debts: ClientDebtDto[]
  debtTotal: number
  debtCount: number
  /** Today's latest completed sales, newest first. */
  recentSales: RecentSaleDto[]
  /** Open repairs: ready for pickup first, then in progress, then waiting (at most 5). */
  services: OpenServiceDto[]
  /** How many repairs are open in all. */
  openServiceCount: number
}

/** Mirrors Service.DTOs.OpenServiceDto: an open repair on the dashboard. */
export interface OpenServiceDto {
  id: number
  /** e.g. "S-0012". */
  number: string
  customerName: string
  device: string
  status: OpenServiceStatus
}

/** One day of the sales chart. */
export interface DaySales {
  date: Date
  total: number
  tickets: number
}

/** One best seller of the week. */
export interface TopProduct {
  name: string
  quantity: number
}
