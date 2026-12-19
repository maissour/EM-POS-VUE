using Service.DTOs;

namespace Service.Interface;

public interface IUsersService
{
    /// <summary>Every user account with its roles (highest first), by name.</summary>
    Task<IReadOnlyList<UserListItemDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>NotFound when there is no such user.</summary>
    Task<ServiceResult<UserListItemDto>> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Replaces the user's name, email, phone and national identity number, and gives them exactly the
    /// role of the request. NotFound; Validation (bad NIN or unknown role, with the field); Conflict when
    /// the email or NIN belongs to another user, or when it would leave the shop without a SUPERADMIN
    /// (each with the field).
    /// </summary>
    Task<ServiceResult<UserListItemDto>> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct = default);
}
