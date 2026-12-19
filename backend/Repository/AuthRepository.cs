using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Repository.Data;
using Repository.Interface;

namespace Repository;

public class AuthRepository(ApplicationDbContext db) : IAuthRepository
{
    // ---------- Users & roles ----------

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.Email == normalizedEmail, ct);

    public Task<bool> AnyUserAsync(CancellationToken ct = default) => db.Users.AnyAsync(ct);

    public Task<bool> NationalIdentityNumberExistsAsync(string nin, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.NationalIdentityNumber == nin, ct);

    public Task<User?> GetUserByEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
        db.Users
            .AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public Task<User?> GetUserByIdAsync(int userId, CancellationToken ct = default) =>
        db.Users
            .AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

    public Task<Role?> GetRoleByCodeAsync(string code, CancellationToken ct = default) =>
        db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Code == code, ct);

    public async Task<bool> TryAddUserAsync(User user, CancellationToken ct = default)
    {
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();

            // Two registrations with the same email raced past the "exists" check: the unique index rejected one.
            if (await EmailExistsAsync(user.Email, ct))
            {
                return false;
            }

            throw;
        }
    }

    public Task UpdatePasswordHashAsync(int userId, string passwordHash, CancellationToken ct = default) =>
        db.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, passwordHash), ct);

    public async Task ChangePasswordAsync(int userId, string passwordHash, DateTime revokedAt, RefreshToken newSessionToken, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await UpdatePasswordHashAsync(userId, passwordHash, ct);
        await RevokeAllUserTokensAsync(userId, revokedAt, RefreshTokenRevokeReasons.PasswordChanged, ct);

        db.RefreshTokens.Add(newSessionToken);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
    }

    // ---------- Password reset tokens ----------

    public Task<DateTime?> GetLastPasswordResetRequestAsync(int userId, CancellationToken ct = default) =>
        db.PasswordResetTokens
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => (DateTime?)t.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public async Task ReplacePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Only the newest link works: older emails become useless as soon as a new one is requested.
        await db.PasswordResetTokens.Where(t => t.UserId == token.UserId).ExecuteDeleteAsync(ct);

        db.PasswordResetTokens.Add(token);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
    }

    public Task<PasswordResetToken?> GetPasswordResetTokenByHashAsync(string tokenHash, CancellationToken ct = default) =>
        db.PasswordResetTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<bool> TryResetPasswordAsync(int resetTokenId, int userId, string passwordHash, DateTime now, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Conditional update = the token can be used once, even by two simultaneous requests.
        var claimed = await db.PasswordResetTokens
            .Where(t => t.Id == resetTokenId && t.UserId == userId && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), ct);

        if (claimed == 0)
        {
            await transaction.RollbackAsync(ct);
            return false;
        }

        await UpdatePasswordHashAsync(userId, passwordHash, ct);
        await RevokeAllUserTokensAsync(userId, now, RefreshTokenRevokeReasons.PasswordReset, ct);
        await db.PasswordResetTokens.Where(t => t.UserId == userId && t.Id != resetTokenId).ExecuteDeleteAsync(ct);

        await transaction.CommitAsync(ct);
        return true;
    }

    // ---------- Refresh tokens ----------

    public async Task AddRefreshTokenAsync(RefreshToken token, CancellationToken ct = default)
    {
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(ct);
    }

    public Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken ct = default) =>
        db.RefreshTokens
            .AsNoTracking()
            .Include(t => t.User).ThenInclude(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<bool> TryRotateRefreshTokenAsync(int currentTokenId, RefreshToken newToken, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Conditional update = optimistic lock: only one request can revoke a still-active token.
        var revoked = await db.RefreshTokens
            .Where(t => t.Id == currentTokenId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, newToken.CreatedAt)
                .SetProperty(t => t.RevokedReason, RefreshTokenRevokeReasons.Rotated)
                .SetProperty(t => t.ReplacedByTokenHash, newToken.TokenHash), ct);

        if (revoked == 0)
        {
            await transaction.RollbackAsync(ct);
            return false;
        }

        db.RefreshTokens.Add(newToken);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public Task<int> RevokeTokenFamilyAsync(string familyId, DateTime revokedAt, string reason, CancellationToken ct = default) =>
        db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, revokedAt)
                .SetProperty(t => t.RevokedReason, reason), ct);

    public Task<int> RevokeUserSessionAsync(int userId, string familyId, DateTime revokedAt, string reason, CancellationToken ct = default) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, revokedAt)
                .SetProperty(t => t.RevokedReason, reason), ct);

    public Task<List<RefreshToken>> GetActiveSessionTokensAsync(int userId, DateTime now, CancellationToken ct = default) =>
        // Rotation guarantees at most one non-revoked token per session, so one row = one session.
        db.RefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

    public Task<int> RevokeAllUserTokensAsync(int userId, DateTime revokedAt, string reason, CancellationToken ct = default) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, revokedAt)
                .SetProperty(t => t.RevokedReason, reason), ct);

    public Task<bool> IsSessionActiveAsync(int userId, string familyId, DateTime now, CancellationToken ct = default) =>
        db.RefreshTokens.AnyAsync(t =>
            t.FamilyId == familyId &&
            t.UserId == userId &&
            t.RevokedAt == null &&
            t.ExpiresAt > now, ct);

    public Task<int> DeleteExpiredTokensAsync(int userId, DateTime now, CancellationToken ct = default) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.ExpiresAt < now)
            .ExecuteDeleteAsync(ct);
}
