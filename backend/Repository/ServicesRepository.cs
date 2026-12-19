using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class ServicesRepository(ApplicationDbContext db) : IServicesRepository
{
    public Task<List<ServiceTicket>> GetTicketsAsync(CancellationToken ct = default) =>
        db.ServiceTickets
            .AsNoTracking()
            .OrderByDescending(s => s.Id)
            .ToListAsync(ct);

    public Task<ServiceTicket?> GetTicketByIdAsync(int id, CancellationToken ct = default) =>
        db.ServiceTickets.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Dictionary<ServiceStatus, int>> CountOpenTicketsAsync(CancellationToken ct = default) =>
        db.ServiceTickets
            .Where(s => s.Status == ServiceStatus.Waiting
                || s.Status == ServiceStatus.InProgress
                || s.Status == ServiceStatus.Ready)
            .GroupBy(s => s.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, ct);

    public async Task<int> GetNextSaleNumberAsync(DateOnly businessDay, CancellationToken ct = default) =>
        (await db.Transactions
            .Where(t => t.BusinessDay == businessDay)
            .MaxAsync(t => (int?)t.TransactionNumber, ct) ?? 0) + 1;

    // SQLite cannot sum decimals stored as text: the service adds them up.
    public Task<List<decimal>> GetCompletedSaleTotalsAsync(DateOnly businessDay, CancellationToken ct = default) =>
        db.Transactions
            .Where(t => t.BusinessDay == businessDay && t.Status == SaleStatus.Completed)
            .Select(t => t.TotalAmount)
            .ToListAsync(ct);

    public void Add(ServiceTicket ticket) => db.ServiceTickets.Add(ticket);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
