namespace Domain.Models;

/// <summary>
/// Application user (table: Users).
/// </summary>
public class User
{
    public int Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    /// <summary>Always stored trimmed and lower-cased (unique).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>PBKDF2 hash produced by ASP.NET Core Identity's PasswordHasher. Never the raw password.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    /// <summary>National identity card number (NIN). Optional.</summary>
    public string? NationalIdentityNumber { get; set; }

    /// <summary>URL or relative path of the profile picture.</summary>
    public string? ImgProfile { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
