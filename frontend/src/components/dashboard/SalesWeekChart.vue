<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { faChartColumn, faTable } from '@fortawesome/free-solid-svg-icons'
import { FontAwesomeIcon } from '@fortawesome/vue-fontawesome'

import {
  Card,
  CardAction,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import { useFormat } from '@/composables/useFormat'
import type { DaySales } from '@/types/home'

/**
 * Column chart of the daily sales total (single series, so no legend: the title names it).
 * Hover or keyboard focus on a day shows its tooltip; only today's column is labeled; a table view
 * gives every value without the chart.
 */
const props = defineProps<{ days: DaySales[] }>()

const { t } = useI18n()
const { money, number, compact, weekday, shortDate } = useFormat()

const view = ref<'chart' | 'table'>('chart')

/** Rounds the top of the axis up to a readable step (1, 2, 2.5, 3, 4, 5 × 10ⁿ), 4 steps high. */
function niceStep(value: number): number {
  const magnitude = 10 ** Math.floor(Math.log10(value))
  const normalized = value / magnitude
  const step = [1, 2, 2.5, 3, 4, 5, 10].find((candidate) => candidate >= normalized) ?? 10
  return step * magnitude
}

// At least 0–100 DZD, so a week without sales still has whole-number steps.
const step = computed(() => niceStep(Math.max(...props.days.map((day) => day.total), 100) / 4))
const ticks = computed(() => [0, 1, 2, 3, 4].map((index) => index * step.value))
const axisMax = computed(() => step.value * 4)

const weekTotal = computed(() => props.days.reduce((sum, day) => sum + day.total, 0))
const lastIndex = computed(() => props.days.length - 1)

function heightPercent(value: number): number {
  return (value / axisMax.value) * 100
}

function dayLabel(index: number, date: Date): string {
  return index === lastIndex.value ? t('dashboard.today') : weekday(date)
}

function tooltipPosition(index: number): string {
  if (index === 0) return 'start-0'
  if (index === lastIndex.value) return 'end-0'
  return 'left-1/2 -translate-x-1/2'
}
</script>

<template>
  <Card>
    <CardHeader>
      <CardTitle>{{ t('dashboard.salesChart.title') }}</CardTitle>
      <CardDescription>
        {{ t('dashboard.salesChart.weekTotal', { total: money(weekTotal) }) }}
      </CardDescription>
      <CardAction>
        <div
          role="group"
          :aria-label="t('dashboard.salesChart.viewLabel')"
          class="flex gap-0.5 rounded-lg bg-muted p-0.5"
        >
          <button
            v-for="option in [
              { value: 'chart', icon: faChartColumn, label: t('dashboard.salesChart.chartView') },
              { value: 'table', icon: faTable, label: t('dashboard.salesChart.tableView') },
            ] as const"
            :key="option.value"
            type="button"
            class="flex size-7 cursor-pointer items-center justify-center rounded-md outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50"
            :class="
              view === option.value
                ? 'bg-background text-foreground shadow-sm'
                : 'text-muted-foreground hover:text-foreground'
            "
            :aria-pressed="view === option.value"
            :aria-label="option.label"
            :title="option.label"
            @click="view = option.value"
          >
            <FontAwesomeIcon :icon="option.icon" class="size-3.5" />
          </button>
        </div>
      </CardAction>
    </CardHeader>

    <CardContent>
      <!-- Chart -->
      <div v-if="view === 'chart'">
        <div class="relative h-52">
          <!-- Gridlines and axis labels (hairline, recessive) -->
          <div
            v-for="tick in ticks"
            :key="tick"
            class="pointer-events-none absolute inset-x-0 flex items-center"
            :style="{ bottom: `${heightPercent(tick)}%` }"
            aria-hidden="true"
          >
            <span
              class="w-12 shrink-0 translate-y-1/2 pe-2 text-end text-[0.7rem] text-muted-foreground tabular-nums"
            >
              {{ compact(tick) }}
            </span>
            <span class="h-px flex-1 translate-y-1/2 bg-border" />
          </div>

          <!-- Columns -->
          <ul class="absolute inset-y-0 start-12 end-0 grid grid-cols-7">
            <li
              v-for="(day, index) in days"
              :key="day.date.toISOString()"
              tabindex="0"
              class="group relative flex h-full items-end justify-center outline-none"
              :aria-label="`${weekday(day.date)} ${shortDate(day.date)}: ${money(day.total)}, ${t('dashboard.ticketsCount', day.tickets)}`"
            >
              <div
                class="relative w-full max-w-6 rounded-t-[4px] bg-[#257de0] transition-[filter] duration-150 group-hover:brightness-90 group-focus-visible:brightness-90 group-focus-visible:ring-3 group-focus-visible:ring-ring/50"
                :style="{ height: `${heightPercent(day.total)}%` }"
              >
                <span
                  v-if="index === lastIndex"
                  class="absolute bottom-full left-1/2 mb-1 -translate-x-1/2 text-xs font-semibold whitespace-nowrap"
                  aria-hidden="true"
                >
                  {{ compact(day.total) }}
                </span>
              </div>

              <!-- Tooltip -->
              <div
                class="pointer-events-none absolute z-10 mb-2 min-w-36 rounded-lg bg-popover px-3 py-2 text-xs text-popover-foreground opacity-0 shadow-lg ring-1 ring-foreground/10 transition-opacity duration-150 group-hover:opacity-100 group-focus-visible:opacity-100"
                :class="tooltipPosition(index)"
                :style="{ bottom: `${heightPercent(day.total)}%` }"
                aria-hidden="true"
              >
                <p class="font-medium">{{ weekday(day.date) }} {{ shortDate(day.date) }}</p>
                <p class="mt-1 flex items-center gap-1.5">
                  <span class="size-2 rounded-full bg-[#257de0]" />
                  <span class="font-semibold">{{ money(day.total) }}</span>
                </p>
                <p class="mt-0.5 text-muted-foreground">
                  {{ t('dashboard.ticketsCount', day.tickets) }}
                </p>
              </div>
            </li>
          </ul>
        </div>

        <!-- Day labels -->
        <div class="ms-12 mt-2 grid grid-cols-7" aria-hidden="true">
          <span
            v-for="(day, index) in days"
            :key="day.date.toISOString()"
            class="truncate text-center text-xs"
            :class="index === lastIndex ? 'font-semibold' : 'text-muted-foreground'"
          >
            {{ dayLabel(index, day.date) }}
          </span>
        </div>
      </div>

      <!-- Table -->
      <table v-else class="w-full text-sm">
        <thead>
          <tr class="border-b text-xs text-muted-foreground">
            <th class="py-2 text-start font-medium">{{ t('dashboard.salesChart.day') }}</th>
            <th class="py-2 text-end font-medium">{{ t('dashboard.salesChart.sales') }}</th>
            <th class="py-2 text-end font-medium">{{ t('dashboard.salesChart.tickets') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="(day, index) in days"
            :key="day.date.toISOString()"
            class="border-b last:border-0"
          >
            <td class="py-2" :class="{ 'font-semibold': index === lastIndex }">
              {{ dayLabel(index, day.date) }}
              <span class="text-muted-foreground">· {{ shortDate(day.date) }}</span>
            </td>
            <td class="py-2 text-end tabular-nums">{{ money(day.total) }}</td>
            <td class="py-2 text-end tabular-nums">{{ number(day.tickets) }}</td>
          </tr>
        </tbody>
      </table>
    </CardContent>
  </Card>
</template>
