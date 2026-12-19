using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Data access for sales (Transactions, their lines and batches) and client payments.
/// </summary>
public interface ISalesRepository
{
    /// <summary>Sales made from <paramref name="from"/> until <paramref name="to"/> (UTC; null = no limit), newest first, with their lines.</summary>
    Task<List<Transaction>> GetAllAsync(DateTime? from, DateTime? to, CancellationToken ct = default);

    /// <summary>
    /// The sale with its lines and the batches it took its units from, tracked so it can be changed
    /// and saved with <see cref="SaveChangesAsync"/>; or null.
    /// </summary>
    Task<Transaction?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>The number the next ticket of this day gets: the highest one + 1 (1 for the first sale).</summary>
    Task<int> GetNextTicketNumberAsync(DateOnly businessDay, CancellationToken ct = default);

    /// <summary>The delivered batches of these products that still have units, oldest first, tracked.</summary>
    Task<List<BatchDetail>> GetBatchesInStockAsync(IReadOnlyCollection<int> productIds, CancellationToken ct = default);

    /// <summary>What the client owes: completed credit sales minus payments (never below 0).</summary>
    Task<decimal> GetClientBalanceAsync(int clientId, CancellationToken ct = default);

    /// <summary>Completed credit sales (of one client, or of every client when null), oldest first.</summary>
    Task<List<Transaction>> GetCreditSalesAsync(int? clientId, CancellationToken ct = default);

    /// <summary>Client payments (of one client, or of every client when null), oldest first.</summary>
    Task<List<ClientPayment>> GetClientPaymentsAsync(int? clientId, CancellationToken ct = default);

    /// <summary>Adds the sale with its lines and batches. Saved with <see cref="SaveChangesAsync"/>.</summary>
    void Add(Transaction sale);

    /// <summary>Adds a client payment. Saved with <see cref="SaveChangesAsync"/>.</summary>
    void AddPayment(ClientPayment payment);

    /// <summary>Saves every tracked change (sales, batches and the products' stock) in one transaction.</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
