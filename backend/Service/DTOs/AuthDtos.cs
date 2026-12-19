using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>Password rules shared by registration and password change.</summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;
    public const string Pattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$";
    public const string PatternMessage = "Password must contain at least one uppercase letter, one lowercase letter and one digit.";
}

public sealed record RegisterRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength)]
    [RegularExpression(PasswordPolicy.Pattern, ErrorMessage = PasswordPolicy.PatternMessage)]
    public string Password { get; init; } = string.Empty;

    [Phone, StringLength(20)]
    public string? PhoneNumber { get; init; }

    /// <summary>
    /// National identity card number (NIN): 18 digits; spaces and dashes are ignored. Optional, but two
    /// accounts cannot share one.
    /// </summary>
    [StringLength(30)]
    public string? NationalIdentityNumber { get; init; }

    /// <summary>Absolute http(s) URL or a relative path such as /images/me.png.</summary>
    [StringLength(500)]
    public string? ImgProfile { get; init; }
}

public sealed record LoginRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(PasswordPolicy.MaxLength)]
    public string Password { get; init; } = string.Empty;

    /// <summary>
    /// "Remember me". False (default): the refresh cookie is deleted when the browser closes and the
    /// session ends after Jwt:NonPersistentSessionHours. True: the cookie persists (Jwt:RefreshTokenDays).
    /// </summary>
    public bool RememberMe { get; init; }
}

public sealed record ChangePasswordRequest
{
    [Required, StringLength(PasswordPolicy.MaxLength)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required, StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength)]
    [RegularExpression(PasswordPolicy.Pattern, ErrorMessage = PasswordPolicy.PatternMessage)]
    public string NewPassword { get; init; } = string.Empty;
}

public sealed record ForgotPasswordRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = string.Empty;
}

public sealed record ResetPasswordRequest
{
    /// <summary>The token from the emailed link (?token=...).</summary>
    [Required, StringLength(200)]
    public string Token { get; init; } = string.Empty;

    [Required, StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength)]
    [RegularExpression(PasswordPolicy.Pattern, ErrorMessage = PasswordPolicy.PatternMessage)]
    public string NewPassword { get; init; } = string.Empty;
}

/// <summary>An active login session (one per device/browser).</summary>
public sealed record SessionDto(
    string SessionId,
    DateTime StartedAt,
    DateTime LastActiveAt,
    DateTime ExpiresAt,
    string? IpAddress,
    string? UserAgent,
    bool IsCurrent);

public sealed record UserDto(
    int Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    string? ImgProfile,
    IReadOnlyList<string> Roles);

/// <summary>
/// Body returned by login/refresh. The refresh token is NOT in the body: it is sent as an HttpOnly cookie.
/// Clients should keep the access token in memory only (never localStorage/sessionStorage).
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    DateTime ExpiresAt,
    UserDto User);

/// <summary>Result of a successful login/refresh: the response body plus the raw refresh token for the cookie.</summary>
public sealed record AuthSession(
    AuthResponse Response,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    bool IsPersistent);

public sealed record AccessToken(string Token, DateTime ExpiresAt);

/// <summary>Request metadata stored with refresh tokens as a risk signal.</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent);
