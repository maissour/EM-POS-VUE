using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class PurchasesRepository(ApplicationDbContext db) : IPurchasesRepository
{
    public Task<List<PurchasesInvoice>> GetAllAsync(CancellationToken ct = default) =>
        db.PurchasesInvoices
            .AsNoTracking()
            .Include(i => i.BatchDetails)
            .OrderByDescending(i => i.InvoiceNumber)
            .AsSplitQuery()
            .ToListAsync(ct);

    public Task<PurchasesInvoice?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.PurchasesInvoices
            .Include(i => i.BatchDetails)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

    public Task<List<PurchasesInvoice>> GetUnpaidReceivedAsync(int supplierId, CancellationToken ct = default) =>
        db.PurchasesInvoices
            .Include(i => i.BatchDetails)
            .Where(i => i.BusinessPartnerId == supplierId
                && i.Status == PurchaseStatus.Received
                && i.PaymentState != PaymentState.Paid)
            .AsSplitQuery()
            .ToListAsync(ct);

    public async Task<int> GetNextInvoiceNumberAsync(CancellationToken ct = default) =>
        (await db.PurchasesInvoices.MaxAsync(i => (int?)i.InvoiceNumber, ct) ?? 0) + 1;

    public void Add(PurchasesInvoice invoice) => db.PurchasesInvoices.Add(invoice);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
