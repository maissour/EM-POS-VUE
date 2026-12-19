using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// The shop's user accounts (Settings &gt; Users and Edit user).
/// </summary>
public interface IUsersRepository
{
    /// <summary>Every user with their roles, by name.</summary>
    Task<List<User>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// The user with their roles, tracked so it can be changed and saved with <see cref="SaveChangesAsync"/>;
    /// or null.
    /// </summary>
    Task<User?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>True when a user other than <paramref name="excludeId"/> has this (normalized) email.</summary>
    Task<bool> EmailExistsAsync(string normalizedEmail, int excludeId, CancellationToken ct = default);

    /// <summary>True when a user other than <paramref name="excludeId"/> has this national identity number.</summary>
    Task<bool> NationalIdentityNumberExistsAsync(string nin, int excludeId, CancellationToken ct = default);

    /// <summary>How many users have the role.</summary>
    Task<int> CountUsersWithRoleAsync(string roleCode, CancellationToken ct = default);

    Task<Role?> GetRoleByCodeAsync(string code, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
