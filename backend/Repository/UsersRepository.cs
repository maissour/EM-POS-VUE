using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class UsersRepository(ApplicationDbContext db) : IUsersRepository
{
    public Task<List<User>> GetAllAsync(CancellationToken ct = default) =>
        db.Users
            .AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.Id)
            .ToListAsync(ct);

    public Task<User?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Users
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<bool> EmailExistsAsync(string normalizedEmail, int excludeId, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.Id != excludeId && u.Email == normalizedEmail, ct);

    public Task<bool> NationalIdentityNumberExistsAsync(string nin, int excludeId, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.Id != excludeId && u.NationalIdentityNumber == nin, ct);

    public Task<int> CountUsersWithRoleAsync(string roleCode, CancellationToken ct = default) =>
        db.Users.CountAsync(u => u.UserRoles.Any(ur => ur.Role.Code == roleCode), ct);

    // Tracked: it is attached to a new UserRole of a tracked user, and must not be inserted again.
    public Task<Role?> GetRoleByCodeAsync(string code, CancellationToken ct = default) =>
        db.Roles.FirstOrDefaultAsync(r => r.Code == code, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
