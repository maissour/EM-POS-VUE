<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { useEventListener } from '@vueuse/core'
import {
  faBarcode,
  faCashRegister,
  faCircleCheck,
  faCircleXmark,
  faScrewdriverWrench,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import CartGrid from '@/components/pos/CartGrid.vue'
import PaymentPanel from '@/components/pos/PaymentPanel.vue'
import SaleCompletedDialog from '@/components/pos/SaleCompletedDialog.vue'
import ScanBar from '@/components/pos/ScanBar.vue'
import RepairsPanel from '@/components/services/RepairsPanel.vue'
import { useBarcodeScanner } from '@/composables/useBarcodeScanner'
import { useCart } from '@/composables/useCart'
import { useFormat } from '@/composables/useFormat'
import type { Product } from '@/data/pos.mock'
import { ticketNumber as formatTicket } from '@/data/sales.mock'
import { describeCommonError } from '@/lib/api/describeError'
import { isApiError } from '@/lib/api/errors'
import { beep } from '@/lib/beep'
import { useClientsStore } from '@/stores/clients'
import { useProductsStore } from '@/stores/products'
import { useServicesStore } from '@/stores/services'
import type { CompletedSale, PaymentMethod } from '@/types/pos'

/**
 * Service page, two tabs: Sell (the till) and Repairs (devices left at the store, RepairsPanel).
 *
 * The till: scan or search products, adjust quantities in the cart, take the payment.
 * Shortcuts: F2 = back to the scan field, F9 = pay. A scanner works even when the field is not focused.
 * Products and clients come from the shared stores (stores/products.ts, stores/clients.ts); the next
 * ticket number and today's sales from the till endpoint (stores/services.ts). Paying saves the sale in
 * the backend: it gets its ticket number, its units leave the stock, and a credit sale goes on the
 * client's account. The cart stays as it is when the sale cannot be saved, and while on the Repairs tab.
 */
const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const cart = useCart()
const catalog = useProductsStore()
const clientsStore = useClientsStore()
const services = useServicesStore()
// Products and clients come from the backend; the till can sell walk-in sales once products are here.
void catalog.load()
void clientsStore.load()
void services.loadTill()
const { money, number } = useFormat()

const scanBar = ref<InstanceType<typeof ScanBar> | null>(null)
const focusScan = () => scanBar.value?.focus()

// ---------- Tabs (?tab=repairs; ?new=1 opens a new repair) ----------

type Tab = 'sell' | 'repairs'
const tab = computed<Tab>(() => (route.query.tab === 'repairs' ? 'repairs' : 'sell'))
/** The Repairs tab is built the first time it is shown, then kept (with its filters). */
const repairsShown = ref(tab.value === 'repairs')
const repairs = ref<InstanceType<typeof RepairsPanel> | null>(null)

function selectTab(value: Tab): void {
  if (value === tab.value) return
  void router.replace({ query: value === 'repairs' ? { tab: 'repairs' } : {} })
}

watch(
  [tab, () => route.query.new],
  async ([value, wantsNew]) => {
    if (value === 'repairs') repairsShown.value = true
    else setTimeout(focusScan)
    if (value === 'repairs' && wantsNew) {
      await nextTick()
      repairs.value?.newTicket()
      void router.replace({ query: { tab: 'repairs' } })
    }
  },
  { immediate: true },
)

// The backend gives the real number when the sale is saved (another till may sell in between).
const ticketNumber = computed(() => formatTicket(services.till?.nextTicket ?? 1))

const clientId = ref('walk-in')
const method = ref<PaymentMethod>('cash')
const received = ref('')

const completedSale = ref<CompletedSale | null>(null)
const dialogOpen = ref(false)

/** Last action, announced to screen readers and shown under the scan field. */
const status = ref<{ kind: 'ok' | 'error'; text: string; key: number } | null>(null)

function setStatus(kind: 'ok' | 'error', text: string): void {
  status.value = { kind, text, key: Date.now() }
  beep(kind)
}

function addProduct(product: Product, quantity = 1): void {
  cart.add(product, quantity)
  setStatus(
    'ok',
    quantity > 1
      ? t('pos.status.addedQty', { quantity, name: product.name })
      : t('pos.status.added', { name: product.name }),
  )
}

/** Text from the scan field or the scanner: "barcode" or "quantity*barcode". */
function handleCode(text: string): void {
  const match = /^(\d{1,3})\s*[*xX×]\s*(.+)$/.exec(text)
  const quantity = match ? Number(match[1]) : 1
  const code = (match ? match[2]! : text).trim()

  const product = catalog.findByBarcode(code)
  if (product?.active) {
    addProduct(product, quantity)
  } else {
    setStatus('error', t('pos.status.notFound', { code }))
  }
}

// A scanner used while the focus is on a button, the cart, etc.
useBarcodeScanner((code) => {
  if (dialogOpen.value || tab.value !== 'sell') return
  handleCode(code)
  focusScan()
})

const clientName = computed(() => clientsStore.find(Number(clientId.value))?.name ?? null)

/** True while the sale is being saved: Pay waits, so a sale cannot be saved twice. */
const saving = ref(false)

function saleError(error: unknown): string {
  const common = describeCommonError(error, t('pos.status.saleNotSaved'))
  if (common) return `${t('pos.status.saleNotSaved')} ${common.message}`
  if (isApiError(error) && (error.status === 400 || error.status === 404)) {
    // A product or the client's account changed meanwhile: show them as they are now.
    void catalog.load(true)
    void clientsStore.load(true)
    return t('pos.status.saleRefused')
  }
  return `${t('pos.status.saleNotSaved')} ${t('errors.generic')}`
}

async function pay(): Promise<void> {
  if (cart.isEmpty.value || saving.value) return
  const total = cart.total.value
  const given = received.value.trim() === '' ? total : Number(received.value.replace(',', '.'))
  if (method.value === 'cash' && !(given >= total)) return
  if (method.value === 'credit') {
    if (!clientName.value) return
    // Credit only for clients allowed it, within their limit.
    const client = clientsStore.find(Number(clientId.value))!
    const check = clientsStore.creditCheck(client.id, total)
    if (check !== 'ok') {
      setStatus(
        'error',
        t(`pos.status.${check}`, {
          name: client.name,
          limit: money(client.creditLimit),
          balance: money(clientsStore.accountOf(client.id).balance),
        }),
      )
      return
    }
  }

  saving.value = true
  try {
    const sale = await services.checkout({
      clientId: clientName.value ? Number(clientId.value) : null,
      method: method.value,
      received: method.value === 'cash' ? given : null,
      lines: cart.lines.value.map((line) => ({
        productId: line.id,
        quantity: line.quantity,
        price: line.price,
      })),
    })
    completedSale.value = {
      ticketNumber: sale.number,
      total: sale.total,
      method: sale.method,
      received: sale.received,
      change: sale.received - sale.total,
      client: sale.client,
    }
    dialogOpen.value = true
  } catch (error) {
    setStatus('error', saleError(error))
  } finally {
    saving.value = false
  }
}

/** After the confirmation dialog: empty till, next ticket number, back to scanning. */
function startNextSale(): void {
  if (!completedSale.value) return
  cart.clear()
  clientId.value = 'walk-in'
  method.value = 'cash'
  received.value = ''
  status.value = null
  completedSale.value = null
  // After the dialog has released the focus (it does so once it has finished closing).
  setTimeout(focusScan)
}

function clearSale(): void {
  cart.clear()
  received.value = ''
  status.value = null
  focusScan()
}

useEventListener(window, 'keydown', (event: KeyboardEvent) => {
  if (dialogOpen.value || tab.value !== 'sell') return
  if (event.key === 'F2') {
    event.preventDefault()
    focusScan()
  } else if (event.key === 'F9') {
    event.preventDefault()
    void pay()
  }
})

onMounted(() => {
  if (tab.value === 'sell') focusScan()
})
</script>

<template>
  <main class="flex flex-1 flex-col bg-muted/30" :class="tab === 'sell' && 'lg:h-svh'">
    <h1 class="sr-only">{{ t('titles.service') }}</h1>

    <!-- Tabs, and today's figures -->
    <div class="flex flex-wrap items-center gap-3 px-4 pt-4 lg:px-6">
      <div
        role="tablist"
        :aria-label="t('servicePage.tabsLabel')"
        class="inline-flex gap-1 rounded-xl bg-card p-1 ring-1 ring-foreground/10"
      >
        <button
          id="tab-sell"
          type="button"
          role="tab"
          aria-controls="panel-sell"
          :aria-selected="tab === 'sell'"
          :tabindex="tab === 'sell' ? 0 : -1"
          class="flex h-9 cursor-pointer items-center gap-2 rounded-lg px-4 text-sm font-medium outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50"
          :class="
            tab === 'sell'
              ? 'bg-primary text-primary-foreground shadow-sm'
              : 'text-muted-foreground hover:bg-muted hover:text-foreground'
          "
          @click="selectTab('sell')"
          @keydown.right.prevent="selectTab('repairs')"
          @keydown.left.prevent="selectTab('repairs')"
        >
          <FontAwesomeIcon :icon="faCashRegister" class="size-3.5" />
          {{ t('servicePage.tabs.sell') }}
        </button>
        <button
          id="tab-repairs"
          type="button"
          role="tab"
          aria-controls="panel-repairs"
          :aria-selected="tab === 'repairs'"
          :tabindex="tab === 'repairs' ? 0 : -1"
          class="flex h-9 cursor-pointer items-center gap-2 rounded-lg px-4 text-sm font-medium outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50"
          :class="
            tab === 'repairs'
              ? 'bg-primary text-primary-foreground shadow-sm'
              : 'text-muted-foreground hover:bg-muted hover:text-foreground'
          "
          @click="selectTab('repairs')"
          @keydown.right.prevent="selectTab('sell')"
          @keydown.left.prevent="selectTab('sell')"
        >
          <FontAwesomeIcon :icon="faScrewdriverWrench" class="size-3.5" />
          {{ t('servicePage.tabs.repairs') }}
          <span
            v-if="services.till?.openServices"
            class="rounded-full px-1.5 text-xs tabular-nums"
            :class="tab === 'repairs' ? 'bg-white/20' : 'bg-muted text-foreground'"
            :title="t('servicePage.openCount', services.till.openServices)"
          >
            {{ number(services.till.openServices) }}
          </span>
        </button>
      </div>

      <div
        v-if="services.till"
        class="ms-auto flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted-foreground"
      >
        <p>
          {{ t('servicePage.today') }}
          <span class="font-medium text-foreground">
            {{ t('servicePage.tickets', services.till.todayTickets) }}
          </span>
          ·
          <span class="font-medium text-foreground tabular-nums">
            {{ money(services.till.todayTotal) }}
          </span>
        </p>
        <button
          v-if="services.till.readyServices && tab === 'sell'"
          type="button"
          class="inline-flex cursor-pointer items-center gap-1.5 rounded-md bg-emerald-50 px-2 py-0.5 text-xs font-medium text-emerald-700 outline-none hover:bg-emerald-100 focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="selectTab('repairs')"
        >
          <FontAwesomeIcon :icon="faCircleCheck" class="size-3" />
          {{ t('servicePage.ready', services.till.readyServices) }}
        </button>
      </div>
    </div>

    <!-- Sell: the till -->
    <div
      v-show="tab === 'sell'"
      id="panel-sell"
      role="tabpanel"
      aria-labelledby="tab-sell"
      class="flex min-h-0 flex-1 flex-col gap-4 p-4 lg:flex-row lg:p-6"
    >
      <!-- Left: scanning and cart -->
      <section class="flex min-h-0 min-w-0 flex-1 flex-col gap-4">
        <div class="space-y-2">
          <ScanBar
            ref="scanBar"
            :products="catalog.activeProducts"
            @submit="handleCode"
            @pick="addProduct"
          />

          <div
            class="flex min-h-6 items-center gap-2 px-1 text-sm"
            role="status"
            aria-live="polite"
          >
            <template v-if="status">
              <span
                :key="status.key"
                class="inline-flex items-center gap-1.5 rounded-md px-2 py-0.5 font-medium duration-300 animate-in fade-in slide-in-from-top-1"
                :class="
                  status.kind === 'ok' ? 'bg-emerald-50 text-emerald-700' : 'bg-red-50 text-red-700'
                "
              >
                <FontAwesomeIcon
                  :icon="status.kind === 'ok' ? faCircleCheck : faCircleXmark"
                  class="size-3.5"
                />
                {{ status.text }}
              </span>
            </template>
            <span v-else class="inline-flex items-center gap-1.5 text-muted-foreground">
              <FontAwesomeIcon :icon="faBarcode" class="size-3.5" />
              {{ t('pos.scan.hint') }}
            </span>
          </div>
        </div>

        <!-- Cart -->
        <div class="flex min-h-80 flex-1 flex-col">
          <h2 class="mb-2 px-1 text-xs font-medium text-muted-foreground">
            {{ t('pos.cart.title') }}
          </h2>
          <CartGrid
            class="min-h-0 flex-1"
            :lines="cart.lines.value"
            :last-line-id="cart.lastLineId.value"
            @set-quantity="cart.setQuantity"
            @remove="cart.remove"
          />
        </div>
      </section>

      <!-- Right: payment -->
      <PaymentPanel
        v-model:client-id="clientId"
        v-model:method="method"
        v-model:received="received"
        class="shrink-0 lg:w-96 lg:overflow-y-auto"
        :ticket-number="ticketNumber"
        :total="cart.total.value"
        :item-count="cart.itemCount.value"
        :line-count="cart.lines.value.length"
        :clients="clientsStore.clients"
        :saving="saving"
        @pay="pay"
        @clear="clearSale"
      />
    </div>

    <!-- Repairs -->
    <div
      v-if="repairsShown"
      v-show="tab === 'repairs'"
      id="panel-repairs"
      role="tabpanel"
      aria-labelledby="tab-repairs"
      class="p-4 lg:p-6"
    >
      <RepairsPanel ref="repairs" />
    </div>

    <SaleCompletedDialog v-model:open="dialogOpen" :sale="completedSale" @closed="startNextSale" />
  </main>
</template>
