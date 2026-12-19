using Domain.Models;
using Microsoft.Extensions.Logging;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// The shop's user accounts, for Settings &gt; Users and Edit user (SUPERADMIN only). Accounts are created
/// through AuthService.RegisterAsync; passwords are changed by their owner.
/// Rules: the email and the national identity number are unique; each user ends up with exactly one
/// role; the shop always keeps at least one SUPERADMIN.
/// </summary>
public sealed class UsersService(IUsersRepository users, ILogger<UsersService> logger) : IUsersService
{
    // Serializes edits, so two of them cannot both demote "the other" last SUPERADMIN.
    private static readonly SemaphoreSlim EditGate = new(1, 1);

    private static readonly Dictionary<string, int> RankByCode =
        RoleCodes.Ranked.Select((code, index) => (code, index)).ToDictionary(x => x.code, x => x.index, StringComparer.Ordinal);

    public async Task<IReadOnlyList<UserListItemDto>> GetAllAsync(CancellationToken ct = default) =>
        (await users.GetAllAsync(ct)).Select(ToDto).ToList();

    public async Task<ServiceResult<UserListItemDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(id, ct);
        return user is null ? NotFound() : ServiceResult<UserListItemDto>.Success(ToDto(user));
    }

    public async Task<ServiceResult<UserListItemDto>> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct = default)
    {
        if (!NationalIdentityNumber.TryNormalize(request.NationalIdentityNumber, out var nin))
        {
            return Failure(ServiceErrorType.Validation, nameof(UpdateUserRequest.NationalIdentityNumber), NationalIdentityNumber.InvalidMessage);
        }

        var roleCode = request.Role.Trim().ToUpperInvariant();
        if (!RankByCode.ContainsKey(roleCode))
        {
            return Failure(ServiceErrorType.Validation, nameof(UpdateUserRequest.Role), "The role must be SUPERADMIN, ADMIN or USER.");
        }

        var email = request.Email.Trim().ToLowerInvariant();

        await EditGate.WaitAsync(ct);
        try
        {
            var user = await users.GetByIdAsync(id, ct);
            if (user is null)
            {
                return NotFound();
            }

            if (await users.EmailExistsAsync(email, id, ct))
            {
                return Failure(ServiceErrorType.Conflict, nameof(UpdateUserRequest.Email), "Another account already uses this email.");
            }

            if (nin is not null && await users.NationalIdentityNumberExistsAsync(nin, id, ct))
            {
                return Failure(ServiceErrorType.Conflict, nameof(UpdateUserRequest.NationalIdentityNumber),
                    "Another account already uses this national identity number.");
            }

            var isSuperAdmin = user.UserRoles.Any(ur => ur.Role.Code == RoleCodes.SuperAdmin);
            if (isSuperAdmin && roleCode != RoleCodes.SuperAdmin
                && await users.CountUsersWithRoleAsync(RoleCodes.SuperAdmin, ct) <= 1)
            {
                return Failure(ServiceErrorType.Conflict, nameof(UpdateUserRequest.Role),
                    "This is the last super administrator: give the role to someone else first.");
            }

            var role = await users.GetRoleByCodeAsync(roleCode, ct)
                ?? throw new InvalidOperationException($"Role '{roleCode}' is missing. Run 'dotnet ef database update'.");

            user.FullName = request.FullName.Trim();
            user.Email = email;
            user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
            user.NationalIdentityNumber = nin;

            // Exactly one role: drop the others, add the new one if missing.
            foreach (var link in user.UserRoles.Where(ur => ur.RoleId != role.Id).ToList())
            {
                user.UserRoles.Remove(link);
            }
            if (user.UserRoles.All(ur => ur.RoleId != role.Id))
            {
                user.UserRoles.Add(new UserRole { RoleId = role.Id, Role = role });
            }

            await users.SaveChangesAsync(ct);
            logger.LogInformation("User {UserId} was updated (role {Role}).", user.Id, roleCode);

            return ServiceResult<UserListItemDto>.Success(ToDto(user));
        }
        finally
        {
            EditGate.Release();
        }
    }

    private static ServiceResult<UserListItemDto> NotFound() =>
        ServiceResult<UserListItemDto>.Failure(ServiceErrorType.NotFound, "No user with this id.");

    private static ServiceResult<UserListItemDto> Failure(ServiceErrorType type, string field, string message) =>
        ServiceResult<UserListItemDto>.FieldFailure(type, field, message);

    private static UserListItemDto ToDto(User user) =>
        new(
            user.Id,
            user.FullName,
            user.Email,
            user.PhoneNumber,
            user.NationalIdentityNumber,
            user.UserRoles
                .Select(ur => ur.Role.Code)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(Rank)
                .ThenBy(code => code, StringComparer.Ordinal)
                .ToList());

    /// <summary>Known roles by rank; unknown codes after them.</summary>
    private static int Rank(string code) => RankByCode.GetValueOrDefault(code, int.MaxValue);
}
