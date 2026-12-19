import { ref } from 'vue'
import { defineStore } from 'pinia'

import { ticketNumber, type SaleLine, type SaleRecord } from '@/data/sales.mock'
import { saleService } from '@/services/sale.service'
import { useClientsStore } from '@/stores/clients'
import { useProductsStore } from '@/stores/products'
import type { PaymentMethod } from '@/types/pos'
import type { CreateSaleRequest, SaleDto } from '@/types/sale'

/** The pages show the sales of the last 90 days (the Sales page compares 30 days with the 30 before). */
export const RECENT_DAYS = 90

export interface NewSale {
  /** Null for a walk-in customer. */
  clientId: number | null
  method: PaymentMethod
  /** Cash handed over (cash sales; null = the exact amount). */
  received: number | null
  lines: { productId: number; quantity: number; price: number }[]
}

/** Body of POST /api/sales (and of the till's checkout). */
export function toRequest(input: NewSale): CreateSaleRequest {
  return {
    clientId: input.clientId,
    paymentMethod: input.method,
    received: input.method === 'cash' ? input.received : null,
    lines: input.lines.map((line) => ({
      productId: line.productId,
      quantity: line.quantity,
      sellPrice: line.price,
    })),
  }
}

function fromDto(dto: SaleDto): SaleRecord {
  const lines: SaleLine[] = dto.lines.map((line) => ({
    productId: line.productId,
    name: line.productName,
    barcode: line.barCode,
    price: line.sellPrice,
    quantity: line.quantity,
    total: line.total,
  }))
  return {
    id: dto.id,
    number: ticketNumber(dto.ticketNumber),
    date: new Date(dto.createdAt),
    client: dto.clientName,
    clientId: dto.clientId,
    cashier: dto.cashierName,
    method: dto.paymentMethod,
    status: dto.status,
    lines,
    items: lines.reduce((sum, line) => sum + line.quantity, 0),
    total: dto.totalAmount,
    received: dto.receivedAmount,
  }
}

/**
 * Sales of the last RECENT_DAYS days, kept in the backend (/api/sales) and shared by the till, the
 * Sales page and the client and product panels. A sale saved at the till takes its units out of
 * stock and a refund puts them back (done by the backend; shown here at once). Credit sales and
 * refunds change the client's account (stores/clients.ts). Changes throw an ApiError when refused.
 */
export const useSalesStore = defineStore('sales', () => {
  const catalog = useProductsStore()
  const sales = ref<SaleRecord[]>([])
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the recent sales once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    const from = new Date()
    from.setHours(0, 0, 0, 0)
    from.setDate(from.getDate() - (RECENT_DAYS - 1))
    pending = saleService
      .list(from)
      .then((list) => {
        sales.value = list.map(fromDto)
        state.value = 'ready'
        loadError.value = null
      })
      .catch((error: unknown) => {
        loadError.value = error
        if (state.value !== 'ready') state.value = 'error'
      })
      .finally(() => {
        pending = null
      })
    return pending
  }

  const find = (id: number) => sales.value.find((sale) => sale.id === id)

  /** Replaces the sale with the saved one, or adds it first (newest first). */
  function put(saved: SaleRecord): SaleRecord {
    const index = sales.value.findIndex((sale) => sale.id === saved.id)
    if (index >= 0) sales.value[index] = saved
    else sales.value.unshift(saved)
    return saved
  }

  /**
   * A sale the backend just saved (here or through the till's checkout, stores/services.ts): it joins
   * the list, its units leave the shown stock, and a credit sale reloads the clients' accounts.
   */
  function record(dto: SaleDto): SaleRecord {
    const saved = put(fromDto(dto))
    catalog.applyStock(
      saved.lines.map((line) => ({ productId: line.productId, quantity: -line.quantity })),
    )
    if (saved.method === 'credit') void useClientsStore().loadAccounts()
    return saved
  }

  /** Saves a sale paid at the till and returns it with its ticket number. */
  async function create(input: NewSale): Promise<SaleRecord> {
    return record(await saleService.create(toRequest(input)))
  }

  /** The client gives everything back: the units go back into stock. */
  async function refund(id: number): Promise<SaleRecord> {
    const saved = put(fromDto(await saleService.refund(id)))
    catalog.applyStock(
      saved.lines.map((line) => ({ productId: line.productId, quantity: line.quantity })),
    )
    if (saved.method === 'credit') void useClientsStore().loadAccounts()
    return saved
  }

  return { sales, state, loadError, load, find, record, create, refund }
})
