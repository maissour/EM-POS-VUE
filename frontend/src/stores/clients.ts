import { computed, ref } from 'vue'
import { defineStore } from 'pinia'

import { clientService } from '@/services/client.service'
import { saleService } from '@/services/sale.service'
import type { ClientDto, SaveClientRequest } from '@/types/client'
import type { ClientAccountEntryDto } from '@/types/sale'

export interface ClientRecord {
  id: number
  name: string
  phone: string
  email: string | null
  address: string | null
  /** Most the client may owe; 0 = no credit allowed. */
  creditLimit: number
  /** Registre du commerce number (business clients). */
  rc: string | null
  /** Numéro d'identification fiscale: 15 digits. */
  nif: string | null
  /** Numéro d'identification statistique: 15 digits. */
  nis: string | null
  notes: string | null
  createdAt: Date
}

export type ClientInput = Omit<ClientRecord, 'id' | 'createdAt'>

export type AccountEntryKind = 'sale' | 'payment'

/** A credit sale, or a payment the client made against their balance. */
export interface AccountEntry {
  /** Unique among entries: "sale-12" or "payment-3". */
  id: string
  clientId: number
  kind: AccountEntryKind
  amount: number
  date: Date
  /** Ticket number of a credit sale. */
  reference: string | null
}

/** clear: owes nothing; owes: has a balance; overdue: part of it is older than 30 days; overLimit: owes more than allowed. */
export type CreditStatus = 'clear' | 'owes' | 'overdue' | 'overLimit'

export interface ClientAccount {
  balance: number
  /** Date of the oldest credit sale not paid yet (payments settle the oldest sales first). */
  oldestUnpaid: Date | null
  status: CreditStatus
}

/** Credit sales older than this are overdue. */
export const OVERDUE_DAYS = 30

function fromDto(dto: ClientDto): ClientRecord {
  return {
    id: dto.id,
    name: dto.name,
    phone: dto.phone,
    email: dto.email || null,
    address: dto.address || null,
    creditLimit: dto.creditLimit,
    rc: dto.registrationNumber || null,
    nif: dto.taxNumber || null,
    nis: dto.statisticalIdentificationNumber || null,
    notes: dto.notes,
    createdAt: new Date(dto.createdAt),
  }
}

function entryFromDto(dto: ClientAccountEntryDto): AccountEntry {
  return {
    id: dto.key,
    clientId: dto.clientId,
    kind: dto.kind,
    amount: dto.amount,
    date: new Date(dto.date),
    reference: dto.reference,
  }
}

function toRequest(input: ClientInput): SaveClientRequest {
  return {
    name: input.name,
    phone: input.phone,
    email: input.email,
    address: input.address,
    registrationNumber: input.rc,
    taxNumber: input.nif,
    statisticalIdentificationNumber: input.nis,
    creditLimit: input.creditLimit,
    notes: input.notes,
  }
}

/**
 * Clients shared by the till (credit sales) and the Client page (details, accounts, payments).
 * The clients are kept in the backend (/api/clients), and so are their accounts: credit sales
 * (/api/sales) and payments (/api/sales/client-payments). A client's balance is their credit sales
 * minus their payments.
 */
export const useClientsStore = defineStore('clients', () => {
  const clients = ref<ClientRecord[]>([])
  const entries = ref<AccountEntry[]>([])
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the clients and their accounts once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    pending = Promise.all([clientService.list(), saleService.clientEntries()])
      .then(([list, accountEntries]) => {
        clients.value = list.map(fromDto)
        entries.value = accountEntries.map(entryFromDto)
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

  const find = (id: number) => clients.value.find((client) => client.id === id)

  const accounts = computed(() => {
    const result = new Map<number, ClientAccount>()
    const overdueBefore = Date.now() - OVERDUE_DAYS * 86_400_000
    for (const client of clients.value) {
      const own = entries.value.filter((entry) => entry.clientId === client.id)
      const sales = own
        .filter((entry) => entry.kind === 'sale')
        .sort((a, b) => a.date.getTime() - b.date.getTime())
      let paid = own.filter((e) => e.kind === 'payment').reduce((sum, e) => sum + e.amount, 0)
      const balance = sales.reduce((sum, sale) => sum + sale.amount, 0) - paid
      let oldestUnpaid: Date | null = null
      for (const sale of sales) {
        if (paid >= sale.amount) {
          paid -= sale.amount
          continue
        }
        oldestUnpaid = sale.date
        break
      }
      const status: CreditStatus =
        balance <= 0
          ? 'clear'
          : balance > client.creditLimit
            ? 'overLimit'
            : oldestUnpaid && oldestUnpaid.getTime() < overdueBefore
              ? 'overdue'
              : 'owes'
      result.set(client.id, { balance: Math.max(0, balance), oldestUnpaid, status })
    }
    return result
  })

  const accountOf = (id: number): ClientAccount =>
    accounts.value.get(id) ?? { balance: 0, oldestUnpaid: null, status: 'clear' }

  /** Account movements of a client, newest first. */
  const entriesOf = (id: number) =>
    entries.value
      .filter((entry) => entry.clientId === id)
      .sort((a, b) => b.date.getTime() - a.date.getTime())

  /** Whether a credit sale of `amount` fits the client's limit; returns the reason when it does not. */
  function creditCheck(id: number, amount: number): 'ok' | 'noCredit' | 'overLimit' {
    const client = find(id)
    if (!client || client.creditLimit <= 0) return 'noCredit'
    return accountOf(id).balance + amount > client.creditLimit ? 'overLimit' : 'ok'
  }

  /**
   * Reloads the accounts only (after a credit sale or a refund at the till). Never throws: on a
   * failure the accounts stay as they were.
   */
  async function loadAccounts(): Promise<void> {
    try {
      entries.value = (await saleService.clientEntries()).map(entryFromDto)
    } catch {
      // Shown as they were; the next load of the clients tries again.
    }
  }

  /** The client pays against their account. Throws an ApiError (400 when more than they owe). */
  async function recordPayment(id: number, amount: number): Promise<void> {
    entries.value.push(entryFromDto(await saleService.payClient(id, amount)))
  }

  /** Creates the client in the backend. Throws an ApiError (400, 409...) when it is refused. */
  async function add(input: ClientInput): Promise<ClientRecord> {
    const created = fromDto(await clientService.create(toRequest(input)))
    clients.value.push(created)
    return created
  }

  /** Saves every field of the client in the backend. Throws an ApiError (400, 404, 409...) when it is refused. */
  async function update(id: number, input: ClientInput): Promise<ClientRecord> {
    const saved = fromDto(await clientService.update(id, toRequest(input)))
    const index = clients.value.findIndex((client) => client.id === id)
    if (index >= 0) clients.value[index] = saved
    else clients.value.push(saved)
    return saved
  }

  /** Client using this phone number (spaces, dots and dashes ignored), if any. */
  const findByPhone = (phone: string) => {
    const digits = phone.replace(/\D/g, '')
    return clients.value.find((client) => client.phone.replace(/\D/g, '') === digits)
  }

  return {
    clients,
    entries,
    state,
    loadError,
    load,
    find,
    findByPhone,
    accountOf,
    entriesOf,
    creditCheck,
    loadAccounts,
    recordPayment,
    add,
    update,
  }
})
