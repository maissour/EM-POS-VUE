import { computed, ref } from 'vue'
import { defineStore } from 'pinia'

import type { Product, ProductCategory } from '@/data/pos.mock'
import { productService } from '@/services/product.service'
import type { ProductDto, SaveProductRequest } from '@/types/product'

export interface CatalogProduct extends Product {
  /** The shop's own reference (SKU). */
  reference: string | null
  /** Latest buying price, for margins and stock value. */
  cost: number
  /** Alert threshold: at or below this quantity the product is "low stock". */
  minStock: number
  /** Inactive products are hidden at the till but kept for the history of sales and purchases. */
  active: boolean
  updatedAt: Date
}

export type ProductInput = Omit<CatalogProduct, 'id' | 'updatedAt'>
export type StockLevel = 'ok' | 'low' | 'out'

/** A stock change the backend already saved: units out (negative, a sale) or back in (a refund). */
export interface StockChange {
  productId: number
  quantity: number
}

const CATEGORIES: readonly ProductCategory[] = [
  'grocery',
  'drinks',
  'dairy',
  'bakery',
  'snacks',
  'hygiene',
]

export function stockLevel(product: Pick<CatalogProduct, 'stock' | 'minStock'>): StockLevel {
  if (product.stock <= 0) return 'out'
  return product.stock <= product.minStock ? 'low' : 'ok'
}

function fromDto(dto: ProductDto): CatalogProduct {
  const category = dto.category as ProductCategory
  return {
    id: dto.id,
    name: dto.description,
    reference: dto.reference || null,
    barcode: dto.barCode,
    category: CATEGORIES.includes(category) ? category : 'grocery',
    price: dto.retailSellPrice,
    cost: dto.purchasePrice,
    stock: dto.stockLevel,
    minStock: dto.minStockLevel,
    active: dto.isActive,
    updatedAt: new Date(dto.updatedAt ?? dto.createdAt),
  }
}

function toRequest(input: ProductInput): SaveProductRequest {
  return {
    description: input.name,
    reference: input.reference,
    barCode: input.barcode,
    category: input.category,
    retailSellPrice: input.price,
    purchasePrice: input.cost,
    stockLevel: input.stock,
    minStockLevel: input.minStock,
    isActive: input.active,
  }
}

/**
 * The product catalog shared by the till, purchases and the Product page, kept in the backend
 * (/api/products). Sales (stores/sales.ts) and deliveries (stores/purchases.ts) change the stock in the
 * backend; this store then shows the new quantities.
 */
export const useProductsStore = defineStore('products', () => {
  const products = ref<CatalogProduct[]>([])
  /** idle: never asked; loading: first load running; ready: loaded; error: the last load failed. */
  const state = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const loadError = ref<unknown>(null)
  let pending: Promise<void> | null = null

  /** Loads the catalog once (again with force). Never throws: failures are in state/loadError. */
  function load(force = false): Promise<void> {
    if (pending) return pending
    if (state.value === 'ready' && !force) return Promise.resolve()
    if (state.value !== 'ready') state.value = 'loading'
    pending = productService
      .list()
      .then((list) => {
        products.value = list.map(fromDto)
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

  /** What the till and the purchase screen can scan or search. */
  const activeProducts = computed(() => products.value.filter((product) => product.active))

  const find = (id: number) => products.value.find((product) => product.id === id)
  const findByBarcode = (barcode: string) =>
    products.value.find((product) => product.barcode === barcode)

  /** Puts the backend's version of a product in the list (replacing the one with its id). */
  function put(saved: CatalogProduct, first = false): void {
    const index = products.value.findIndex((product) => product.id === saved.id)
    if (index >= 0) products.value[index] = saved
    else if (first) products.value.unshift(saved)
    else products.value.push(saved)
  }

  /** Creates the product in the backend. Throws an ApiError (400, 409...) when it is refused. */
  async function add(input: ProductInput): Promise<CatalogProduct> {
    const created = fromDto(await productService.create(toRequest(input)))
    put(created, true)
    return created
  }

  /** Saves everything but the stock in the backend. Throws an ApiError (400, 404, 409...) when refused. */
  async function update(id: number, input: ProductInput): Promise<CatalogProduct> {
    const saved = fromDto(await productService.update(id, toRequest(input)))
    put(saved)
    return saved
  }

  /** Stock count: the quantity found on the shelves replaces the recorded one. Throws an ApiError. */
  async function countStock(id: number, quantity: number): Promise<CatalogProduct> {
    const saved = fromDto(await productService.countStock(id, quantity))
    put(saved)
    return saved
  }

  /**
   * Shows stock changes the backend has already saved (a sale or a refund), without reloading the
   * whole catalog. The stock never goes below zero, as in the backend.
   */
  function applyStock(changes: StockChange[]): void {
    for (const change of changes) {
      const product = find(change.productId)
      if (!product || change.quantity === 0) continue
      product.stock = Math.max(0, product.stock + change.quantity)
      product.updatedAt = new Date()
    }
  }

  return {
    products,
    state,
    loadError,
    load,
    activeProducts,
    find,
    findByBarcode,
    add,
    update,
    countStock,
    applyStock,
  }
})
