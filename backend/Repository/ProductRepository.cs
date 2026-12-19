using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class ProductRepository(ApplicationDbContext db) : IProductRepository
{
    public Task<List<Product>> GetAllAsync(CancellationToken ct = default) =>
        db.Products
            .AsNoTracking()
            .OrderByDescending(p => p.IsActive)
            .ThenBy(p => p.Description)
            .ToListAsync(ct);

    public Task<Product?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<List<Product>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        db.Products.Where(p => ids.Contains(p.Id)).ToListAsync(ct);

    public Task<Product?> FindByBarCodeAsync(string barCode, int? excludeId = null, CancellationToken ct = default) =>
        db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.BarCode == barCode && (excludeId == null || p.Id != excludeId), ct);

    public async Task AddAsync(Product product, CancellationToken ct = default)
    {
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
