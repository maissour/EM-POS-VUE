using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Read-only data for the Home dashboard: recent sales, stock alerts and clients' credit accounts.
/// </summary>
public interface IHomeRepository
{
    /// <summary>
    /// Completed (not refunded) sales of the store days <paramref name="from"/> to <paramref name="to"/>,
    /// newest first, with their lines and the batches their units came from (for the cost of what was sold).
    /// </summary>
    Task<List<Transaction>> GetCompletedSalesAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

    /// <summary>The current buying price of these products, by product id.</summary>
    Task<Dictionary<int, decimal>> GetPurchasePricesAsync(IReadOnlyCollection<int> productIds, CancellationToken ct = default);

    /// <summary>Active products at or below their minimum stock, emptiest first.</summary>
    Task<List<Product>> GetLowStockProductsAsync(CancellationToken ct = default);

    /// <summary>Completed credit sales of every client, oldest first.</summary>
    Task<List<Transaction>> GetCreditSalesAsync(CancellationToken ct = default);

    /// <summary>Payments of every client against their credit account, oldest first.</summary>
    Task<List<ClientPayment>> GetClientPaymentsAsync(CancellationToken ct = default);

    /// <summary>Repair tickets still open (waiting, in progress or ready).</summary>
    Task<List<ServiceTicket>> GetOpenServiceTicketsAsync(CancellationToken ct = default);

    /// <summary>The current name of these clients, by client id.</summary>
    Task<Dictionary<int, string>> GetClientNamesAsync(IReadOnlyCollection<int> clientIds, CancellationToken ct = default);
}
