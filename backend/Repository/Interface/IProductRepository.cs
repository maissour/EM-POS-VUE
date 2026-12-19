using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Data access for products.
/// </summary>
public interface IProductRepository
{
    /// <summary>Every product, active ones first, then by name.</summary>
    Task<List<Product>> GetAllAsync(CancellationToken ct = default);

    /// <summary>The product, tracked so it can be changed and saved with <see cref="SaveChangesAsync"/>; or null.</summary>
    Task<Product?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>The products with these ids, tracked (missing ids are simply absent).</summary>
    Task<List<Product>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>The product with this barcode, other than <paramref name="excludeId"/>; or null.</summary>
    Task<Product?> FindByBarCodeAsync(string barCode, int? excludeId = null, CancellationToken ct = default);

    Task AddAsync(Product product, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
