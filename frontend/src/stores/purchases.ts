import { ref } from 'vue'
import { defineStore } from 'pinia'

import { purchaseNumber, type Purchase, type PurchaseLine } from '@/data/purchases.mock'
import { purchaseService } from '@/services/purchase.service'
import { useProductsStore } from '@/stores/products'
import type { CreatePurchaseRequest, PurchaseDto } from '@/types/purchase'

export interface NewPurchase {
  supplierId: number
  reference: string | null
  lines: PurchaseLine[]
  /** true: the goods are here now; false: an order to be delivered on `expectedAt`. */
  received: boolean
  expectedAt: Date | null
  paid: number
}

const startOfDay = (value: string) => new Date(new Date(value).setHours(0, 0, 0, 0))

function fromDto(dto: PurchaseDto): Purchase {
  const lines: PurchaseLine[] = dto.lines.map((line) => ({
    productId: line.productId,
    name: line.productName,
    barcode: line.barCode,
    cost: line.purchasePrice,
    quantity: line.quantity,
    total: line.total,
  }))
  return {
    id: dto.id,
    number: purchaseNumber(dto.invoiceNumber),
    supplierId: dto.supplierId,
    supplierName: dto.supplierName,
    reference: dto.reference,
    date: new Date(dto.orderedAt),
    expectedAt: dto.expectedAt ? new Date(dto.expectedAt) : null,
    receivedAt: dto.receivedAt ? new Date(dto.receivedAt) : null,
    status: dto.status,
    lines,
    items: lines.reduce((sum, line) => sum + line.quantity, 0),
    total: dto.totalAmount,
    paid: dto.paidAmount,
    // A due date is a day: the purchase is overdue from the next day on.
    dueDate: dto.dueDate ? startOfDay(dto.dueDate) : null,
  }
}

function toRequest(input: NewPurchase): CreatePurchaseRequest {
  return {
    supplierId: input.supplierId,
    reference: input.reference,
    received: input.received,
    expectedAt: input.received || !input.expectedAt ? null : input.expectedAt.toISOString(),
    paid: input.paid,
    lines: input.lines.map((line) => ({
      productId: line.productId,
      quantity: line.quantity,
      purchasePrice: line.cost,
    })),
  }
}

/**
 * Purchases from suppliers, kept in the backend (/api/purchases) and shared by the Purchases list,
 * the New purchase screen and the Supplier page. Receiving goods (a purchase saved as received, or an
 * order marked received) puts them into stock in the backend; the catalog is then reloaded.
 * Every change throws an ApiError when the backend refuses it.
 */
export const usePurchasesStore = defineStore('purchases', () => {
  const catalog = useProductsStore()
  const purchases = ref<Purchase[]>([])
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the purchases once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    pending = purchaseService
      .list()
      .then((list) => {
        purchases.value = list.map(fromDto)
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

  const find = (id: number) => purchases.value.find((purchase) => purchase.id === id)

  /** Replaces the purchase with the saved one, or adds it first (newest first). */
  function put(saved: Purchase): Purchase {
    const index = purchases.value.findIndex((purchase) => purchase.id === saved.id)
    if (index >= 0) purchases.value[index] = saved
    else purchases.value.unshift(saved)
    return saved
  }

  /** The backend changed the stock and buying prices of the products received: show them. */
  const refreshStock = () => void catalog.load(true)

  /** Saves a new purchase (received goods go into stock) and returns it. */
  async function add(input: NewPurchase): Promise<Purchase> {
    const saved = put(fromDto(await purchaseService.create(toRequest(input))))
    if (saved.status === 'received') refreshStock()
    return saved
  }

  /** The goods of an order arrived: they go into stock. */
  async function receive(id: number): Promise<Purchase> {
    const saved = put(fromDto(await purchaseService.receive(id)))
    refreshStock()
    return saved
  }

  /** Cancels an order nothing was paid on. */
  async function cancel(id: number): Promise<Purchase> {
    return put(fromDto(await purchaseService.cancel(id)))
  }

  /** Records a payment to the supplier on one purchase. */
  async function pay(id: number, amount: number): Promise<Purchase> {
    return put(fromDto(await purchaseService.pay(id, amount)))
  }

  /** Pays a supplier: the backend settles its received purchases, the oldest due first. */
  async function paySupplier(supplierId: number, amount: number): Promise<Purchase[]> {
    return (await purchaseService.paySupplier(supplierId, amount)).map((dto) => put(fromDto(dto)))
  }

  return { purchases, state, loadError, load, find, add, receive, cancel, pay, paySupplier }
})
