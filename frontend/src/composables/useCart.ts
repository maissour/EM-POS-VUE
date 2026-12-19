import { computed, ref } from 'vue'

import type { Product } from '@/data/pos.mock'

export interface CartLine {
  /** Line id (the product id: scanning the same product again adds to its line). */
  id: number
  product: Product
  barcode: string
  name: string
  price: number
  quantity: number
  total: number
}

/**
 * The sale being built at the till. The most recent line is first, so the item just scanned is always
 * on the first page of the table.
 */
export function useCart() {
  const lines = ref<CartLine[]>([])
  /** Id of the line touched last (highlighted in the table). */
  const lastLineId = ref<number | null>(null)

  function add(product: Product, quantity = 1): CartLine {
    const existing = lines.value.find((line) => line.id === product.id)
    if (existing) {
      setQuantity(existing.id, existing.quantity + quantity)
      // Move it to the top: it is the item the cashier is looking at.
      lines.value = [existing, ...lines.value.filter((line) => line !== existing)]
      lastLineId.value = existing.id
      return existing
    }

    const line: CartLine = {
      id: product.id,
      product,
      barcode: product.barcode ?? '',
      name: product.name,
      price: product.price,
      quantity,
      total: product.price * quantity,
    }
    lines.value = [line, ...lines.value]
    lastLineId.value = line.id
    return line
  }

  function setQuantity(id: number, quantity: number): void {
    const line = lines.value.find((item) => item.id === id)
    if (!line) return
    if (quantity <= 0) {
      remove(id)
      return
    }
    line.quantity = quantity
    line.total = line.price * quantity
    lastLineId.value = id
  }

  function remove(id: number): void {
    lines.value = lines.value.filter((line) => line.id !== id)
    if (lastLineId.value === id) lastLineId.value = lines.value[0]?.id ?? null
  }

  function clear(): void {
    lines.value = []
    lastLineId.value = null
  }

  const itemCount = computed(() => lines.value.reduce((sum, line) => sum + line.quantity, 0))
  const total = computed(() => lines.value.reduce((sum, line) => sum + line.total, 0))
  const isEmpty = computed(() => lines.value.length === 0)

  return { lines, lastLineId, add, setQuantity, remove, clear, itemCount, total, isEmpty }
}
