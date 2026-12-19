using Service.DTOs;

namespace Service.Interface;

public interface IHomeService
{
    /// <summary>
    /// The Home dashboard for the store's current day: today's and yesterday's figures, the last 7 days,
    /// low stock, best sellers, client debts, today's latest sales and the open repairs. All zeros and empty lists while
    /// nothing has been sold.
    /// </summary>
    Task<HomeDto> GetAsync(CancellationToken ct = default);
}
