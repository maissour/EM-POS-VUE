namespace Domain.Models;

/// <summary>
/// Role (table: Roles). <see cref="Code"/> is what ends up in the JWT "role" claim,
/// e.g. [Authorize(Roles = RoleCodes.Admin)].
/// </summary>
public class Role
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

/// <summary>
/// Codes of the seeded roles (ADMIN and USER by the initial migration, SUPERADMIN by AddSuperAdminRole).
/// </summary>
public static class RoleCodes
{
    public const string SuperAdmin = "SUPERADMIN";
    public const string Admin = "ADMIN";
    public const string User = "USER";

    /// <summary>Roles that manage the shop's accounts (Settings &gt; Create user).</summary>
    public static readonly IReadOnlyList<string> Managers = [SuperAdmin, Admin];

    /// <summary>Highest first: used to sort a user's roles.</summary>
    public static readonly IReadOnlyList<string> Ranked = [SuperAdmin, Admin, User];
}
