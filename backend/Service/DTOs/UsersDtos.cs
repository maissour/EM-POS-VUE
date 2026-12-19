using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>
/// A user account in the Settings &gt; Users list and the Edit user page. Never carries the password hash.
/// <see cref="Roles"/> are role codes, highest first (SUPERADMIN, ADMIN, USER).
/// </summary>
public sealed record UserListItemDto(
    int Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    string? NationalIdentityNumber,
    IReadOnlyList<string> Roles);

/// <summary>
/// Body of PUT /api/users/{id}: replaces the user's details and gives them exactly one role.
/// The password is not changed here.
/// </summary>
public sealed record UpdateUserRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Phone, StringLength(20)]
    public string? PhoneNumber { get; init; }

    /// <summary>18 digits; spaces and dashes are ignored. Empty removes it.</summary>
    [StringLength(30)]
    public string? NationalIdentityNumber { get; init; }

    /// <summary>SUPERADMIN, ADMIN or USER.</summary>
    [Required, StringLength(50)]
    public string Role { get; init; } = string.Empty;
}
