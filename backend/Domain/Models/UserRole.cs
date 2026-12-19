namespace Domain.Models;

/// <summary>
/// Many-to-many link between users and roles (table: UserRoles).
/// </summary>
public class UserRole
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int RoleId { get; set; }

    public User User { get; set; } = null!;

    public Role Role { get; set; } = null!;
}
