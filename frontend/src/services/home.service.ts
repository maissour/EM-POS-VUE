import { request } from '@/lib/api/http'
import type { HomeDto } from '@/types/home'

/** Endpoint of Presentation/Controllers/HomeController.cs in the .NET backend (signed-in users). */
export const homeService = {
  /**
   * GET /api/home: the day at a glance (today and yesterday, the last 7 days, low stock, best sellers,
   * client debts, today's latest sales). Zeros and empty lists while nothing has been sold.
   */
  get(signal?: AbortSignal): Promise<HomeDto> {
    return request<HomeDto>('/api/home', { auth: true, signal })
  },
}
