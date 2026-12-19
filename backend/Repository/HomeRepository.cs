using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class HomeRepository(ApplicationDbContext db) : IHomeRepository
{
    public Task<List<Transaction>> GetCompletedSalesAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        db.Transactions
            .AsNoTracking()
            .Include(t => t.Lines)
            .Include(t => t.BatchTransaction)
                .ThenInclude(bt => bt.BatchDetail)
            .Where(t => t.Status == SaleStatus.Completed && t.BusinessDay >= from && t.BusinessDay <= to)
            .OrderByDescending(t => t.Id)
            .AsSplitQuery()
            .ToListAsync(ct);

    public Task<Dictionary<int, decimal>> GetPurchasePricesAsync(IReadOnlyCollection<int> productIds, CancellationToken ct = default) =>
        db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.PurchasePrice, ct);

    public async Task<List<Product>> GetLowStockProductsAsync(CancellationToken ct = default)
    {
        // SQLite compares decimals stored as text as text: compare them here.
        var active = await db.Products.AsNoTracking().Where(p => p.IsActive).ToListAsync(ct);
        return active
            .Where(p => p.StockLevel <= p.MinStockLevel)
            .OrderBy(p => p.StockLevel > 0)
            .ThenBy(p => p.MinStockLevel == 0 ? 1 : p.StockLevel / p.MinStockLevel)
            .ThenBy(p => p.Description)
            .ToList();
    }

    public Task<List<Transaction>> GetCreditSalesAsync(CancellationToken ct = default) =>
        db.Transactions
            .AsNoTracking()
            .Where(t => t.ClientId != null
                && t.PaymentMethod == PaymentMethod.Credit
                && t.Status == SaleStatus.Completed)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);

    public Task<List<ClientPayment>> GetClientPaymentsAsync(CancellationToken ct = default) =>
        db.ClientPayments
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

    public Task<List<ServiceTicket>> GetOpenServiceTicketsAsync(CancellationToken ct = default) =>
        db.ServiceTickets
            .AsNoTracking()
            .Where(s => s.Status == ServiceStatus.Waiting
                || s.Status == ServiceStatus.InProgress
                || s.Status == ServiceStatus.Ready)
            .ToListAsync(ct);

    public Task<Dictionary<int, string>> GetClientNamesAsync(IReadOnlyCollection<int> clientIds, CancellationToken ct = default) =>
        db.Clients
            .AsNoTracking()
            .Where(c => clientIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);
}
