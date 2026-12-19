using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Data access for suppliers.
/// </summary>
public interface ISupplierRepository
{
    /// <summary>Every supplier, active ones first, then by name.</summary>
    Task<List<Supplier>> GetAllAsync(CancellationToken ct = default);

    /// <summary>The supplier, tracked so it can be changed and saved with <see cref="SaveChangesAsync"/>; or null.</summary>
    Task<Supplier?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// The supplier whose phone has these digits (spaces, dots and dashes ignored), other than
    /// <paramref name="excludeId"/>; or null.
    /// </summary>
    Task<Supplier?> FindByPhoneDigitsAsync(string digits, int? excludeId = null, CancellationToken ct = default);

    Task AddAsync(Supplier supplier, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
