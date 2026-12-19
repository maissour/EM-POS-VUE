using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class SalesRepository(ApplicationDbContext db) : ISalesRepository
{
    public Task<List<Transaction>> GetAllAsync(DateTime? from, DateTime? to, CancellationToken ct = default) =>
        db.Transactions
            .AsNoTracking()
            .Include(t => t.Lines)
            .Where(t => (from == null || t.CreatedAt >= from) && (to == null || t.CreatedAt <= to))
            .OrderByDescending(t => t.Id)
            .AsSplitQuery()
            .ToListAsync(ct);

    public Task<Transaction?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Transactions
            .Include(t => t.Lines)
            .Include(t => t.BatchTransaction)
                .ThenInclude(bt => bt.BatchDetail)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<int> GetNextTicketNumberAsync(DateOnly businessDay, CancellationToken ct = default) =>
        (await db.Transactions
            .Where(t => t.BusinessDay == businessDay)
            .MaxAsync(t => (int?)t.TransactionNumber, ct) ?? 0) + 1;

    public Task<List<BatchDetail>> GetBatchesInStockAsync(IReadOnlyCollection<int> productIds, CancellationToken ct = default) =>
        db.BatchDetails
            .Where(b => productIds.Contains(b.ProductId) && b.ProductStockLevel > 0)
            .OrderBy(b => b.Id) // batches are created as goods arrive: the lowest id is the oldest
            .ToListAsync(ct);

    public async Task<decimal> GetClientBalanceAsync(int clientId, CancellationToken ct = default)
    {
        // SQLite cannot sum decimals stored as text: add them up here.
        var sold = await db.Transactions
            .Where(t => t.ClientId == clientId
                && t.PaymentMethod == PaymentMethod.Credit
                && t.Status == SaleStatus.Completed)
            .Select(t => t.TotalAmount)
            .ToListAsync(ct);
        var paid = await db.ClientPayments
            .Where(p => p.ClientId == clientId)
            .Select(p => p.Amount)
            .ToListAsync(ct);
        return Math.Max(0, sold.Sum() - paid.Sum());
    }

    public Task<List<Transaction>> GetCreditSalesAsync(int? clientId, CancellationToken ct = default) =>
        db.Transactions
            .AsNoTracking()
            .Where(t => t.ClientId != null
                && (clientId == null || t.ClientId == clientId)
                && t.PaymentMethod == PaymentMethod.Credit
                && t.Status == SaleStatus.Completed)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);

    public Task<List<ClientPayment>> GetClientPaymentsAsync(int? clientId, CancellationToken ct = default) =>
        db.ClientPayments
            .AsNoTracking()
            .Where(p => clientId == null || p.ClientId == clientId)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

    public void Add(Transaction sale) => db.Transactions.Add(sale);

    public void AddPayment(ClientPayment payment) => db.ClientPayments.Add(payment);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
