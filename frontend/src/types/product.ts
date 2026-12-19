/** Mirrors Service.DTOs.ProductDto from the .NET backend (GET /api/products). */
export interface ProductDto {
  id: number
  /** Name shown at the till. */
  description: string
  /** The store's own reference (SKU), or empty. */
  reference: string
  /** EAN-13 / EAN-8 / UPC, or null. */
  barCode: string | null
  category: string
  retailSellPrice: number
  purchasePrice: number
  stockLevel: number
  minStockLevel: number
  isActive: boolean
  /** UTC, ISO 8601. */
  createdAt: string
  updatedAt: string | null
}

/** Mirrors Service.DTOs.SaveProductRequest (body of POST /api/products and PUT /api/products/{id}). */
export interface SaveProductRequest {
  description: string
  reference: string | null
  /** 8 to 14 digits, unique among products (409 otherwise); null = no barcode. */
  barCode: string | null
  category: string
  retailSellPrice: number
  purchasePrice: number
  /** Opening stock; ignored by PUT (use a stock count or stock movements). */
  stockLevel: number
  minStockLevel: number
  isActive: boolean
}

/** Mirrors Service.DTOs.StockMovement: one line of a sale (negative) or a delivery (positive). */
export interface StockMovement {
  productId: number
  quantity: number
  /** For a delivery: the unit cost paid, which becomes the product's buying price. */
  purchasePrice?: number | null
}
