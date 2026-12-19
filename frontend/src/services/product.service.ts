import { request } from '@/lib/api/http'
import type { ProductDto, SaveProductRequest, StockMovement } from '@/types/product'

/** Endpoints of Presentation/Controllers/ProductController.cs in the .NET backend (signed-in users). */
export const productService = {
  /** GET /api/products: every product, active ones first, then by name. */
  list(signal?: AbortSignal): Promise<ProductDto[]> {
    return request<ProductDto[]>('/api/products', { auth: true, signal })
  },

  /** GET /api/products/{id}: 404 when there is no such product. */
  get(id: number, signal?: AbortSignal): Promise<ProductDto> {
    return request<ProductDto>(`/api/products/${id}`, { auth: true, signal })
  },

  /** GET /api/products/barcode/{code}: the scanned product, or 404. */
  byBarcode(code: string, signal?: AbortSignal): Promise<ProductDto> {
    return request<ProductDto>(`/api/products/barcode/${encodeURIComponent(code)}`, {
      auth: true,
      signal,
    })
  },

  /** POST /api/products: 201 with the new product, 400 on bad data, 409 when the barcode is already used. */
  create(data: SaveProductRequest, signal?: AbortSignal): Promise<ProductDto> {
    return request<ProductDto>('/api/products', { method: 'POST', body: data, auth: true, signal })
  },

  /** PUT /api/products/{id}: changes everything but the stock. 400, 404, or 409 on a barcode already used. */
  update(id: number, data: SaveProductRequest, signal?: AbortSignal): Promise<ProductDto> {
    return request<ProductDto>(`/api/products/${id}`, {
      method: 'PUT',
      body: data,
      auth: true,
      signal,
    })
  },

  /** POST /api/products/{id}/stock-count: the counted quantity replaces the recorded stock. */
  countStock(id: number, quantity: number, signal?: AbortSignal): Promise<ProductDto> {
    return request<ProductDto>(`/api/products/${id}/stock-count`, {
      method: 'POST',
      body: { quantity },
      auth: true,
      signal,
    })
  },

  /**
   * POST /api/products/stock-movements: every line of one sale or one delivery, applied together
   * (404 and nothing changes when a product is unknown). Returns the changed products.
   */
  moveStock(movements: StockMovement[], signal?: AbortSignal): Promise<ProductDto[]> {
    return request<ProductDto[]>('/api/products/stock-movements', {
      method: 'POST',
      body: { movements },
      auth: true,
      signal,
    })
  },
}
