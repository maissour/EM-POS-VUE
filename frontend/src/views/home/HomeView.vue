<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import {
  faBoxOpen,
  faCartPlus,
  faCashRegister,
  faCircleXmark,
  faCoins,
  faReceipt,
  faRotateRight,
  faScrewdriverWrench,
  faSpinner,
  faTriangleExclamation,
  faUserPlus,
  faWallet,
} from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import SalesWeekChart from '@/components/dashboard/SalesWeekChart.vue'
import StatCard from '@/components/dashboard/StatCard.vue'
import TopProductsCard from '@/components/dashboard/TopProductsCard.vue'
import ServiceStatusBadge from '@/components/services/ServiceStatusBadge.vue'
import { Button } from '@/components/ui/button'
import {
  Card,
  CardAction,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'
import { describeCommonError } from '@/lib/api/describeError'
import { useAuthStore } from '@/stores/auth'
import { useHomeStore } from '@/stores/home'

/** Home: the day at a glance for the shop, computed by the backend (/api/home) at each visit. */
const { t } = useI18n()
const auth = useAuthStore()
const store = useHomeStore()
const { money, number, longDate, time, daysAgo } = useFormat()

const now = new Date()

const greeting = computed(() => {
  const name = auth.user?.fullName.trim().split(/\s+/)[0] ?? ''
  const hour = now.getHours()
  const key = hour < 12 ? 'morning' : hour < 18 ? 'afternoon' : 'evening'
  return t(`dashboard.greeting.${key}`, { name })
})

const quickActions = [
  { to: '/service', label: 'dashboard.quickActions.newSale', icon: faCashRegister, primary: true },
  {
    to: '/service?tab=repairs&new=1',
    label: 'dashboard.quickActions.newService',
    icon: faScrewdriverWrench,
  },
  { to: '/purchases', label: 'dashboard.quickActions.newPurchase', icon: faCartPlus },
  { to: '/products', label: 'dashboard.quickActions.addProduct', icon: faBoxOpen },
  { to: '/clients', label: 'dashboard.quickActions.addClient', icon: faUserPlus },
] as const

// Fresh figures at each visit; the last ones stay on screen while they reload.
onMounted(() => store.load(true))

const loadError = computed(() =>
  store.state === 'error'
    ? (describeCommonError(store.loadError, t('dashboard.loadFailedTitle')) ?? {
        title: t('dashboard.loadFailedTitle'),
        message: t('errors.generic'),
      })
    : null,
)

const average = (sales: number, tickets: number) => (tickets ? sales / tickets : 0)
const averageToday = computed(() =>
  store.data ? average(store.data.todayFigures.sales, store.data.todayFigures.tickets) : 0,
)
const averageYesterday = computed(() =>
  store.data ? average(store.data.yesterdayFigures.sales, store.data.yesterdayFigures.tickets) : 0,
)

const paymentClass = {
  cash: 'bg-muted text-foreground',
  card: 'bg-sky-50 text-sky-700',
  credit: 'bg-amber-50 text-amber-800',
} as const

const viewAllClass =
  'text-xs font-medium text-muted-foreground underline-offset-4 outline-none hover:text-foreground hover:underline focus-visible:ring-3 focus-visible:ring-ring/50 rounded-sm'
</script>

<template>
  <main class="flex-1 bg-muted/30">
    <div class="space-y-6 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">
      <!-- Greeting -->
      <header>
        <h1 class="text-2xl font-semibold tracking-tight">{{ greeting }}</h1>
        <p class="mt-1 text-sm text-muted-foreground">{{ longDate(now) }}</p>
      </header>

      <!-- Quick actions -->
      <nav :aria-label="t('dashboard.quickActions.label')" class="flex flex-wrap gap-2">
        <Button
          v-for="action in quickActions"
          :key="action.to"
          as-child
          :variant="'primary' in action ? 'default' : 'outline'"
          size="lg"
          class="h-10 px-4"
        >
          <RouterLink :to="action.to">
            <FontAwesomeIcon :icon="action.icon" />
            {{ t(action.label) }}
          </RouterLink>
        </Button>
      </nav>

      <p
        v-if="store.state === 'loading'"
        role="status"
        class="flex items-center justify-center gap-2 rounded-xl border border-dashed bg-card p-10 text-sm text-muted-foreground"
      >
        <FontAwesomeIcon :icon="faSpinner" class="size-4 animate-spin" />
        {{ t('dashboard.loading') }}
      </p>
      <div
        v-else-if="loadError"
        role="alert"
        class="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed border-destructive/40 bg-card p-10 text-center"
      >
        <span
          class="flex size-12 items-center justify-center rounded-2xl bg-destructive/10 text-destructive"
          aria-hidden="true"
        >
          <FontAwesomeIcon :icon="faTriangleExclamation" class="size-5" />
        </span>
        <p class="font-medium">{{ loadError.title }}</p>
        <p class="max-w-sm text-sm text-muted-foreground">{{ loadError.message }}</p>
        <button
          type="button"
          class="mt-1 flex h-9 cursor-pointer items-center gap-2 rounded-lg border bg-card px-4 text-sm font-medium outline-none transition-colors hover:bg-muted focus-visible:ring-3 focus-visible:ring-ring/50"
          @click="store.load(true)"
        >
          <FontAwesomeIcon :icon="faRotateRight" class="size-3.5" />
          {{ t('dashboard.retry') }}
        </button>
      </div>

      <template v-else-if="store.data">
        <!-- Today's figures -->
        <section class="grid grid-cols-2 gap-3 lg:grid-cols-4 lg:gap-4">
          <StatCard
            :label="t('dashboard.stats.salesToday')"
            :value="money(store.data.todayFigures.sales)"
            :icon="faCoins"
            :current="store.data.todayFigures.sales"
            :previous="store.data.yesterdayFigures.sales"
          />
          <StatCard
            :label="t('dashboard.stats.tickets')"
            :value="number(store.data.todayFigures.tickets)"
            :icon="faReceipt"
            :current="store.data.todayFigures.tickets"
            :previous="store.data.yesterdayFigures.tickets"
          />
          <StatCard
            :label="t('dashboard.stats.averageTicket')"
            :value="money(averageToday)"
            :icon="faCashRegister"
            :current="averageToday"
            :previous="averageYesterday"
          />
          <StatCard
            :label="t('dashboard.stats.grossProfit')"
            :value="money(store.data.todayFigures.grossProfit)"
            :icon="faWallet"
            :current="store.data.todayFigures.grossProfit"
            :previous="store.data.yesterdayFigures.grossProfit"
          />
        </section>

        <!-- Sales chart + low stock -->
        <section class="grid gap-4 lg:grid-cols-3">
          <SalesWeekChart :days="store.data.week" class="lg:col-span-2" />

          <Card>
            <CardHeader>
              <CardTitle>{{ t('dashboard.lowStock.title') }}</CardTitle>
              <CardDescription>
                {{ t('dashboard.lowStock.description', store.data.lowStockCount) }}
              </CardDescription>
              <CardAction>
                <RouterLink to="/purchases" :class="viewAllClass">
                  {{ t('dashboard.lowStock.reorder') }}
                </RouterLink>
              </CardAction>
            </CardHeader>
            <CardContent>
              <p
                v-if="!store.data.lowStock.length"
                class="py-6 text-center text-sm text-muted-foreground"
              >
                {{ t('dashboard.lowStock.empty') }}
              </p>
              <ul v-else class="divide-y">
                <li
                  v-for="item in store.data.lowStock"
                  :key="item.productId"
                  class="flex items-center gap-3 py-2.5 first:pt-0 last:pb-0"
                >
                  <div class="min-w-0 flex-1">
                    <p class="truncate text-sm font-medium">{{ item.name }}</p>
                    <p class="text-xs text-muted-foreground">
                      <template v-if="item.code"
                        ><span dir="ltr">{{ item.code }}</span> ·</template
                      >
                      {{ t('dashboard.lowStock.min', { n: number(item.minStock) }) }}
                    </p>
                  </div>
                  <span
                    class="inline-flex shrink-0 items-center gap-1 rounded-md px-2 py-0.5 text-xs font-medium"
                    :class="
                      item.stock === 0 ? 'bg-red-50 text-red-700' : 'bg-amber-50 text-amber-800'
                    "
                  >
                    <FontAwesomeIcon
                      :icon="item.stock === 0 ? faCircleXmark : faTriangleExclamation"
                      class="size-3"
                    />
                    {{
                      item.stock === 0
                        ? t('dashboard.lowStock.outOfStock')
                        : t('dashboard.lowStock.left', { n: number(item.stock) })
                    }}
                  </span>
                </li>
              </ul>
            </CardContent>
          </Card>
        </section>

        <!-- Top products, debts, repairs -->
        <section class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
          <TopProductsCard :products="store.data.topProducts" />

          <Card>
            <CardHeader>
              <CardTitle>{{ t('dashboard.debts.title') }}</CardTitle>
              <CardDescription>{{ t('dashboard.debts.description') }}</CardDescription>
              <CardAction>
                <RouterLink to="/clients" :class="viewAllClass">{{
                  t('dashboard.viewAll')
                }}</RouterLink>
              </CardAction>
            </CardHeader>
            <CardContent class="flex flex-1 flex-col">
              <p
                v-if="!store.data.debts.length"
                class="py-6 text-center text-sm text-muted-foreground"
              >
                {{ t('dashboard.debts.empty') }}
              </p>
              <ul v-else class="divide-y">
                <li
                  v-for="debt in store.data.debts"
                  :key="debt.clientId"
                  class="flex items-center gap-3 py-2.5 first:pt-0"
                >
                  <div class="min-w-0 flex-1">
                    <p class="truncate text-sm font-medium">{{ debt.name }}</p>
                    <p class="text-xs text-muted-foreground">
                      {{ t('dashboard.debts.since', { when: daysAgo(new Date(debt.since)) }) }}
                    </p>
                  </div>
                  <span class="shrink-0 text-sm font-semibold tabular-nums">
                    {{ money(debt.amount) }}
                  </span>
                </li>
              </ul>
              <div
                v-if="store.data.debts.length"
                class="mt-auto flex items-center justify-between rounded-lg bg-muted px-3 py-2 text-sm"
              >
                <span class="text-muted-foreground">{{ t('dashboard.debts.total') }}</span>
                <span class="font-semibold tabular-nums">{{ money(store.data.debtTotal) }}</span>
              </div>
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>{{ t('dashboard.services.title') }}</CardTitle>
              <CardDescription>{{
                t('dashboard.services.description', store.data.openServiceCount)
              }}</CardDescription>
              <CardAction>
                <RouterLink to="/service?tab=repairs" :class="viewAllClass">{{
                  t('dashboard.viewAll')
                }}</RouterLink>
              </CardAction>
            </CardHeader>
            <CardContent>
              <div
                v-if="!store.data.services.length"
                class="flex flex-col items-center gap-3 py-6 text-center text-sm text-muted-foreground"
              >
                <p>{{ t('dashboard.services.empty') }}</p>
                <Button as-child variant="outline" size="sm">
                  <RouterLink to="/service?tab=repairs&new=1">
                    <FontAwesomeIcon :icon="faScrewdriverWrench" class="size-3" />
                    {{ t('dashboard.quickActions.newService') }}
                  </RouterLink>
                </Button>
              </div>
              <ul v-else class="divide-y">
                <li
                  v-for="service in store.data.services"
                  :key="service.id"
                  class="flex items-center gap-3 py-2.5 first:pt-0"
                >
                  <div class="min-w-0 flex-1">
                    <p class="truncate text-sm font-medium">{{ service.device }}</p>
                    <p class="truncate text-xs text-muted-foreground">
                      <span dir="ltr">{{ service.number }}</span> · {{ service.customerName }}
                    </p>
                  </div>
                  <ServiceStatusBadge :status="service.status" class="shrink-0" />
                </li>
              </ul>
            </CardContent>
          </Card>
        </section>

        <!-- Recent sales -->
        <Card>
          <CardHeader>
            <CardTitle>{{ t('dashboard.recentSales.title') }}</CardTitle>
            <CardDescription>{{ t('dashboard.recentSales.description') }}</CardDescription>
            <CardAction>
              <RouterLink to="/sales" :class="viewAllClass">{{
                t('dashboard.viewAll')
              }}</RouterLink>
            </CardAction>
          </CardHeader>
          <CardContent class="overflow-x-auto">
            <div
              v-if="!store.data.recentSales.length"
              class="flex flex-col items-center gap-3 py-6 text-center"
            >
              <p class="text-sm text-muted-foreground">{{ t('dashboard.recentSales.empty') }}</p>
              <Button as-child size="sm">
                <RouterLink to="/service">
                  <FontAwesomeIcon :icon="faCashRegister" />
                  {{ t('dashboard.quickActions.newSale') }}
                </RouterLink>
              </Button>
            </div>
            <table v-else class="w-full min-w-xl text-sm">
              <thead>
                <tr class="border-b text-xs text-muted-foreground">
                  <th class="py-2 pe-3 text-start font-medium">
                    {{ t('dashboard.recentSales.ticket') }}
                  </th>
                  <th class="py-2 pe-3 text-start font-medium">
                    {{ t('dashboard.recentSales.time') }}
                  </th>
                  <th class="py-2 pe-3 text-start font-medium">
                    {{ t('dashboard.recentSales.client') }}
                  </th>
                  <th class="py-2 pe-3 text-end font-medium">
                    {{ t('dashboard.recentSales.items') }}
                  </th>
                  <th class="py-2 pe-3 text-start font-medium">
                    {{ t('dashboard.recentSales.payment') }}
                  </th>
                  <th class="py-2 text-end font-medium">{{ t('dashboard.recentSales.total') }}</th>
                </tr>
              </thead>
              <tbody>
                <tr
                  v-for="sale in store.data.recentSales"
                  :key="sale.id"
                  class="border-b transition-colors last:border-0 hover:bg-muted/50"
                >
                  <td class="py-2.5 pe-3 font-medium">
                    <span dir="ltr">{{ sale.ticket }}</span>
                  </td>
                  <td class="py-2.5 pe-3 text-muted-foreground tabular-nums">
                    {{ time(new Date(sale.createdAt)) }}
                  </td>
                  <td class="py-2.5 pe-3">
                    <span v-if="sale.clientName">{{ sale.clientName }}</span>
                    <span v-else class="text-muted-foreground">{{
                      t('dashboard.recentSales.walkIn')
                    }}</span>
                  </td>
                  <td class="py-2.5 pe-3 text-end tabular-nums">{{ number(sale.items) }}</td>
                  <td class="py-2.5 pe-3">
                    <span
                      class="inline-flex rounded-md px-2 py-0.5 text-xs font-medium"
                      :class="paymentClass[sale.paymentMethod]"
                    >
                      {{ t(`dashboard.recentSales.paymentMethod.${sale.paymentMethod}`) }}
                    </span>
                  </td>
                  <td class="py-2.5 text-end font-semibold tabular-nums">
                    {{ money(sale.total) }}
                  </td>
                </tr>
              </tbody>
            </table>
          </CardContent>
        </Card>
      </template>
    </div>
  </main>
</template>
