using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Data access for clients.
/// </summary>
public interface IClientRepository
{
    /// <summary>Every client, by name.</summary>
    Task<List<Client>> GetAllAsync(CancellationToken ct = default);

    /// <summary>The client, tracked so it can be changed and saved with <see cref="SaveChangesAsync"/>; or null.</summary>
    Task<Client?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// The client whose phone has these digits (spaces, dots and dashes ignored), other than
    /// <paramref name="excludeId"/>; or null.
    /// </summary>
    Task<Client?> FindByPhoneDigitsAsync(string digits, int? excludeId = null, CancellationToken ct = default);

    Task AddAsync(Client client, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
