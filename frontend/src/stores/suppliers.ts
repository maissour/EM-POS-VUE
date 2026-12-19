import { computed, ref } from 'vue'
import { defineStore } from 'pinia'

import type { ProductCategory } from '@/data/pos.mock'
import type { Purchase } from '@/data/purchases.mock'
import { supplierService } from '@/services/supplier.service'
import { usePurchasesStore } from '@/stores/purchases'
import type { SaveSupplierRequest, SupplierDto } from '@/types/supplier'

export interface SupplierRecord {
  id: number
  name: string
  phone: string
  /** Person to call at the supplier (sales rep or driver). */
  contact: string | null
  email: string | null
  address: string | null
  /** Product categories the supplier delivers. */
  categories: ProductCategory[]
  /** Days to pay after delivery; 0 = paid on delivery. */
  paymentTermDays: number
  /** Days between two deliveries. */
  every: number
  /** Numéro d'identification fiscale: 15 digits. */
  nif: string | null
  /** Numéro d'identification statistique: 15 digits. */
  nis: string | null
  /** Registre du commerce number. */
  rc: string | null
  notes: string | null
  /** Inactive suppliers are kept for the history but cannot receive new purchases. */
  active: boolean
  createdAt: Date
}

export type SupplierInput = Omit<SupplierRecord, 'id' | 'createdAt'>

/** clear: nothing to pay; owes: invoices not due yet; dueSoon: one is due within 7 days; overdue: one is past its due date. */
export type SupplierStatus = 'clear' | 'owes' | 'dueSoon' | 'overdue'

export interface OpenInvoice {
  purchase: Purchase
  /** Still to pay on this purchase. */
  balance: number
  /** Last day to pay (the delivery day for suppliers paid on delivery). */
  due: Date
  overdue: boolean
}

export interface SupplierAccount {
  balance: number
  /** Part of the balance past its due date. */
  overdue: number
  /** Part of the balance due within the next 7 days. */
  dueSoon: number
  /** Received purchases not fully paid, the oldest due first. */
  invoices: OpenInvoice[]
  status: SupplierStatus
}

/** Invoices due within this many days are "due soon". */
export const DUE_SOON_DAYS = 7

const DAY = 86_400_000

const CATEGORIES: readonly ProductCategory[] = [
  'grocery',
  'drinks',
  'dairy',
  'bakery',
  'snacks',
  'hygiene',
]

function fromDto(dto: SupplierDto): SupplierRecord {
  return {
    id: dto.id,
    name: dto.name,
    phone: dto.phone,
    contact: dto.contactName || null,
    email: dto.email || null,
    address: dto.address || null,
    categories: dto.categories.filter((category): category is ProductCategory =>
      CATEGORIES.includes(category as ProductCategory),
    ),
    paymentTermDays: dto.paymentTermDays,
    every: dto.deliveryEveryDays,
    nif: dto.taxNumber || null,
    nis: dto.statisticalIdentificationNumber || null,
    rc: dto.registrationNumber || null,
    notes: dto.notes,
    active: dto.isActive,
    createdAt: new Date(dto.createdAt),
  }
}

function toRequest(input: SupplierInput): SaveSupplierRequest {
  return {
    name: input.name,
    phone: input.phone,
    contactName: input.contact,
    email: input.email,
    address: input.address,
    registrationNumber: input.rc,
    taxNumber: input.nif,
    statisticalIdentificationNumber: input.nis,
    categories: input.categories,
    paymentTermDays: input.paymentTermDays,
    deliveryEveryDays: input.every,
    notes: input.notes,
    isActive: input.active,
  }
}

/**
 * Suppliers shared by the Supplier page and the purchase screens, kept in the backend
 * (/api/suppliers). What the shop owes a supplier is read from its received purchases
 * (stores/purchases.ts, still in memory only); a payment settles the oldest invoices first.
 */
export const useSuppliersStore = defineStore('suppliers', () => {
  const suppliers = ref<SupplierRecord[]>([])
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the suppliers once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    pending = supplierService
      .list()
      .then((list) => {
        suppliers.value = list.map(fromDto)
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

  const find = (id: number) => suppliers.value.find((supplier) => supplier.id === id)

  /** Suppliers that can receive a new purchase. */
  const activeSuppliers = computed(() => suppliers.value.filter((supplier) => supplier.active))

  const accounts = computed(() => {
    const purchases = usePurchasesStore().purchases
    const today = new Date().setHours(0, 0, 0, 0)
    const soon = today + DUE_SOON_DAYS * DAY

    const result = new Map<number, SupplierAccount>()
    for (const supplier of suppliers.value) {
      result.set(supplier.id, { balance: 0, overdue: 0, dueSoon: 0, invoices: [], status: 'clear' })
    }
    for (const purchase of purchases) {
      const balance = purchase.total - purchase.paid
      const account = result.get(purchase.supplierId)
      if (purchase.status !== 'received' || balance <= 0 || !account) continue
      const due = purchase.dueDate ?? new Date(new Date(purchase.receivedAt!).setHours(0, 0, 0, 0))
      const overdue = due.getTime() < today
      account.invoices.push({ purchase, balance, due, overdue })
      account.balance += balance
      if (overdue) account.overdue += balance
      else if (due.getTime() <= soon) account.dueSoon += balance
    }
    for (const account of result.values()) {
      account.invoices.sort((a, b) => a.due.getTime() - b.due.getTime())
      account.status = account.overdue
        ? 'overdue'
        : account.dueSoon
          ? 'dueSoon'
          : account.balance
            ? 'owes'
            : 'clear'
    }
    return result
  })

  const accountOf = (id: number): SupplierAccount =>
    accounts.value.get(id) ?? { balance: 0, overdue: 0, dueSoon: 0, invoices: [], status: 'clear' }

  /**
   * Pays a supplier: the amount settles the open invoices, the oldest due first (done by the backend).
   * Throws an ApiError when it is refused (400: more than what is owed).
   */
  async function pay(id: number, amount: number): Promise<void> {
    await usePurchasesStore().paySupplier(id, amount)
  }

  /** Creates the supplier in the backend. Throws an ApiError (400, 409...) when it is refused. */
  async function add(input: SupplierInput): Promise<SupplierRecord> {
    const created = fromDto(await supplierService.create(toRequest(input)))
    suppliers.value.push(created)
    return created
  }

  /** Saves every field of the supplier in the backend. Throws an ApiError (400, 404, 409...) when it is refused. */
  async function update(id: number, input: SupplierInput): Promise<SupplierRecord> {
    const saved = fromDto(await supplierService.update(id, toRequest(input)))
    const index = suppliers.value.findIndex((supplier) => supplier.id === id)
    if (index >= 0) suppliers.value[index] = saved
    else suppliers.value.push(saved)
    // Purchases keep the supplier's name as it was on the invoice.
    return saved
  }

  /** Supplier using this phone number (spaces, dots and dashes ignored), if any. */
  const findByPhone = (phone: string) => {
    const digits = phone.replace(/\D/g, '')
    return suppliers.value.find((supplier) => supplier.phone.replace(/\D/g, '') === digits)
  }

  return {
    suppliers,
    state,
    loadError,
    load,
    activeSuppliers,
    find,
    findByPhone,
    accountOf,
    pay,
    add,
    update,
  }
})
