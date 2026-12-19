import { ref } from 'vue'
import { defineStore } from 'pinia'

import type { SaleRecord } from '@/data/sales.mock'
import { servicesService } from '@/services/services.service'
import { toRequest, useSalesStore, type NewSale } from '@/stores/sales'
import type {
  OpenServiceStatus,
  SaveServiceTicketRequest,
  ServiceTicket,
  ServiceTicketDto,
  TillDto,
} from '@/types/service'

const date = (value: string | null) => (value ? new Date(value) : null)

function fromDto(dto: ServiceTicketDto): ServiceTicket {
  return {
    ...dto,
    createdAt: new Date(dto.createdAt),
    updatedAt: date(dto.updatedAt),
    readyAt: date(dto.readyAt),
    deliveredAt: date(dto.deliveredAt),
    cancelledAt: date(dto.cancelledAt),
  }
}

export const isOpen = (ticket: ServiceTicket) =>
  ticket.status === 'waiting' || ticket.status === 'inProgress' || ticket.status === 'ready'

/**
 * The Service page (/api/services): the till's figures (next ticket, today's sales, open repairs),
 * the till's checkout, and the repair tickets. A sale saved at the till also goes to the sales store
 * (stores/sales.ts), so the Sales page and the stock show it at once. Changes throw an ApiError when
 * refused.
 */
export const useServicesStore = defineStore('services', () => {
  const salesStore = useSalesStore()

  const till = ref<TillDto | null>(null)
  const tillError = ref<unknown>(null)
  let tillPending: Promise<void> | null = null

  /** Loads the till's figures again. Never throws: a failure is in tillError, the old figures stay. */
  function loadTill(): Promise<void> {
    if (tillPending) return tillPending
    tillPending = servicesService
      .till()
      .then((dto) => {
        till.value = dto
        tillError.value = null
      })
      .catch((error: unknown) => {
        tillError.value = error
      })
      .finally(() => {
        tillPending = null
      })
    return tillPending
  }

  /** Saves a sale paid at the till; the till's figures come back with it. */
  async function checkout(input: NewSale): Promise<SaleRecord> {
    const result = await servicesService.checkout(toRequest(input))
    till.value = result.till
    return salesStore.record(result.sale)
  }

  const tickets = ref<ServiceTicket[]>([])
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the repairs once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    pending = servicesService
      .tickets()
      .then((list) => {
        tickets.value = list.map(fromDto)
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

  const find = (id: number) => tickets.value.find((ticket) => ticket.id === id)

  /** Replaces the ticket with the saved one, or adds it first (newest first); the counts follow. */
  function put(dto: ServiceTicketDto): ServiceTicket {
    const saved = fromDto(dto)
    const index = tickets.value.findIndex((ticket) => ticket.id === saved.id)
    if (index >= 0) tickets.value[index] = saved
    else tickets.value.unshift(saved)
    void loadTill()
    return saved
  }

  async function add(input: SaveServiceTicketRequest): Promise<ServiceTicket> {
    return put(await servicesService.create(input))
  }

  async function update(id: number, input: SaveServiceTicketRequest): Promise<ServiceTicket> {
    return put(await servicesService.update(id, input))
  }

  async function setStatus(id: number, status: OpenServiceStatus): Promise<ServiceTicket> {
    return put(await servicesService.setStatus(id, status))
  }

  /** Picked up: the rest is paid in cash (received null = the exact amount) or by card. */
  async function deliver(
    id: number,
    method: 'cash' | 'card',
    received: number | null,
  ): Promise<ServiceTicket> {
    return put(await servicesService.deliver(id, method, method === 'cash' ? received : null))
  }

  async function cancel(id: number): Promise<ServiceTicket> {
    return put(await servicesService.cancel(id))
  }

  return {
    till,
    tillError,
    loadTill,
    checkout,
    tickets,
    state,
    loadError,
    load,
    find,
    add,
    update,
    setStatus,
    deliver,
    cancel,
  }
})
