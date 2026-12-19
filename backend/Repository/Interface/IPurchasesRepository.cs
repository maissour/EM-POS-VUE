using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Data access for purchases (PurchasesInvoices) and their lines (BatchDetails).
/// Every purchase is returned with its lines.
/// </summary>
public interface IPurchasesRepository
{
    /// <summary>Every purchase, newest first.</summary>
    Task<List<PurchasesInvoice>> GetAllAsync(CancellationToken ct = default);

    /// <summary>The purchase, tracked so it can be changed and saved with <see cref="SaveChangesAsync"/>; or null.</summary>
    Task<PurchasesInvoice?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>The supplier's received purchases that are not fully paid, tracked.</summary>
    Task<List<PurchasesInvoice>> GetUnpaidReceivedAsync(int supplierId, CancellationToken ct = default);

    /// <summary>The number the next purchase gets: the highest one + 1 (1 for the first purchase).</summary>
    Task<int> GetNextInvoiceNumberAsync(CancellationToken ct = default);

    /// <summary>Adds the purchase with its lines. Saved with <see cref="SaveChangesAsync"/>.</summary>
    void Add(PurchasesInvoice invoice);

    /// <summary>Saves every tracked change (the purchases and the products' stock) in one transaction.</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
