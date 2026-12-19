using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class ClientRepository(ApplicationDbContext db) : IClientRepository
{
    public Task<List<Client>> GetAllAsync(CancellationToken ct = default) =>
        db.Clients
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

    public Task<Client?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Clients.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Client?> FindByPhoneDigitsAsync(string digits, int? excludeId = null, CancellationToken ct = default) =>
        db.Clients
            .AsNoTracking()
            .Where(c => excludeId == null || c.Id != excludeId)
            // Translated to SQLite replace(): compares the numbers whatever their spacing.
            .FirstOrDefaultAsync(c => c.Phone.Replace(" ", "").Replace(".", "").Replace("-", "") == digits, ct);

    public async Task AddAsync(Client client, CancellationToken ct = default)
    {
        db.Clients.Add(client);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
