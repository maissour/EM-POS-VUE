using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class SupplierRepository(ApplicationDbContext db) : ISupplierRepository
{
    public Task<List<Supplier>> GetAllAsync(CancellationToken ct = default) =>
        db.Suppliers
            .AsNoTracking()
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.Name)
            .ToListAsync(ct);

    public Task<Supplier?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Supplier?> FindByPhoneDigitsAsync(string digits, int? excludeId = null, CancellationToken ct = default) =>
        db.Suppliers
            .AsNoTracking()
            .Where(s => excludeId == null || s.Id != excludeId)
            // Translated to SQLite replace(): compares the numbers whatever their spacing.
            .FirstOrDefaultAsync(s => s.Phone.Replace(" ", "").Replace(".", "").Replace("-", "") == digits, ct);

    public async Task AddAsync(Supplier supplier, CancellationToken ct = default)
    {
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
