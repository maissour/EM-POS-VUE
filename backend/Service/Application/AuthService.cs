using System.Net;
using Domain.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;
using Service.Settings;

namespace Service.Application;

public sealed class AuthService(
    IAuthRepository authRepository,
    ITokenService tokenService,
    IPasswordHasher<User> passwordHasher,
    IOptions<JwtSettings> jwtSettings,
    IOptions<PasswordResetSettings> passwordResetSettings,
    IEmailQueue emailQueue,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidCredentials = "Invalid email or password.";
    private const string InvalidRefreshToken = "The refresh token is invalid or has expired. Please log in again.";
    private const string UnknownResetEmail = "No account uses this email address. Check it and try again.";
    private const string InvalidResetToken = "This password reset link is invalid or has expired. Please request a new one.";

    /// <summary>Minimum delay between two reset emails for the same account (limits email flooding).</summary>
    private static readonly TimeSpan ResetEmailCooldown = TimeSpan.FromMinutes(1);

    // Hash used when the email does not exist, so a failed login takes the same time
    // whether or not the account exists (prevents user enumeration by timing).
    private static string? _dummyPasswordHash;

    private readonly JwtSettings _jwt = jwtSettings.Value;
    private readonly PasswordResetSettings _passwordReset = passwordResetSettings.Value;

    // ---------------------------------------------------------------- Register

    public async Task<ServiceResult<UserDto>> RegisterAsync(RegisterRequest request, IReadOnlyCollection<string>? callerRoles, CancellationToken ct = default)
    {
        // No public sign-up: accounts are created by an ADMIN or SUPERADMIN. The first account of a new
        // installation is the only one created anonymously, and it becomes SUPERADMIN so someone can
        // manage the others.
        string roleCode;
        if (callerRoles is null)
        {
            if (await authRepository.AnyUserAsync(ct))
            {
                return ServiceResult<UserDto>.Failure(ServiceErrorType.Unauthorized,
                    "Sign in to create an account: there is no public sign-up.");
            }

            roleCode = RoleCodes.SuperAdmin;
        }
        else if (!callerRoles.Any(r => RoleCodes.Managers.Contains(r, StringComparer.Ordinal)))
        {
            return ServiceResult<UserDto>.Failure(ServiceErrorType.Forbidden,
                "Only an administrator can create accounts.");
        }
        else
        {
            roleCode = RoleCodes.User;
        }

        var email = NormalizeEmail(request.Email);

        if (!IsValidImageReference(request.ImgProfile))
        {
            return ServiceResult<UserDto>.Failure(ServiceErrorType.Validation,
                "ImgProfile must be an absolute http(s) URL or a relative path.");
        }

        // NIN: stored as its 18 digits (spaces and dashes typed for readability are dropped).
        if (!NationalIdentityNumber.TryNormalize(request.NationalIdentityNumber, out var nin))
        {
            return ServiceResult<UserDto>.FieldFailure(ServiceErrorType.Validation, nameof(RegisterRequest.NationalIdentityNumber),
                NationalIdentityNumber.InvalidMessage);
        }

        if (await authRepository.EmailExistsAsync(email, ct))
        {
            return ServiceResult<UserDto>.Failure(ServiceErrorType.Conflict, "An account with this email already exists.");
        }

        if (nin is not null && await authRepository.NationalIdentityNumberExistsAsync(nin, ct))
        {
            return ServiceResult<UserDto>.FieldFailure(ServiceErrorType.Conflict, nameof(RegisterRequest.NationalIdentityNumber),
                "Another account already uses this national identity number.");
        }

        var role = await authRepository.GetRoleByCodeAsync(roleCode, ct)
            ?? throw new InvalidOperationException($"Role '{roleCode}' is missing. Run 'dotnet ef database update'.");

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            NationalIdentityNumber = nin,
            ImgProfile = string.IsNullOrWhiteSpace(request.ImgProfile) ? null : request.ImgProfile.Trim(),
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        user.UserRoles.Add(new UserRole { RoleId = role.Id });

        if (!await authRepository.TryAddUserAsync(user, ct))
        {
            return ServiceResult<UserDto>.Failure(ServiceErrorType.Conflict, "An account with this email already exists.");
        }

        logger.LogInformation("User {UserId} registered.", user.Id);

        return ServiceResult<UserDto>.Success(ToDto(user, [role.Code]));
    }

    // ---------------------------------------------------------------- Login

    public async Task<ServiceResult<AuthSession>> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken ct = default)
    {
        var user = await authRepository.GetUserByEmailAsync(NormalizeEmail(request.Email), ct);

        if (user is null)
        {
            passwordHasher.VerifyHashedPassword(new User(), GetDummyPasswordHash(), request.Password);
            logger.LogInformation("Failed login: unknown email from {IpAddress}.", client.IpAddress);
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, InvalidCredentials);
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

        if (verification == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Failed login for user {UserId} from {IpAddress}.", user.Id, client.IpAddress);
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, InvalidCredentials);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // Hash parameters were strengthened since this password was stored: upgrade it transparently.
            await authRepository.UpdatePasswordHashAsync(user.Id, passwordHasher.HashPassword(user, request.Password), ct);
        }

        var now = UtcNow();
        await authRepository.DeleteExpiredTokensAsync(user.Id, now, ct);

        var (refreshToken, rawRefreshToken) = CreateNewSessionToken(user.Id, client, now, request.RememberMe);
        await authRepository.AddRefreshTokenAsync(refreshToken, ct);

        logger.LogInformation("User {UserId} logged in (session {SessionId}).", user.Id, refreshToken.FamilyId);

        return ServiceResult<AuthSession>.Success(CreateSession(user, refreshToken, rawRefreshToken));
    }

    // ---------------------------------------------------------------- Refresh

    public async Task<ServiceResult<AuthSession>> RefreshAsync(string refreshToken, ClientInfo client, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, InvalidRefreshToken);
        }

        var current = await authRepository.GetRefreshTokenByHashAsync(tokenService.HashRefreshToken(refreshToken), ct);
        if (current is null)
        {
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, InvalidRefreshToken);
        }

        var now = UtcNow();

        if (current.RevokedAt is not null)
        {
            if (current.RevokedReason == RefreshTokenRevokeReasons.Rotated)
            {
                await HandleTokenReuseAsync(current, client, now, ct);
            }

            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, InvalidRefreshToken);
        }

        if (current.ExpiresAt <= now || current.SessionExpiresAt <= now)
        {
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, InvalidRefreshToken);
        }

        if (!string.Equals(current.UserAgent, client.UserAgent, StringComparison.Ordinal))
        {
            // Risk signal only (IP/user-agent change is normal on mobile networks), never a hard block.
            logger.LogWarning(
                "Refresh for user {UserId} (session {SessionId}) from a different user-agent. Previous IP {PreviousIp}, current IP {CurrentIp}.",
                current.UserId, current.FamilyId, current.CreatedByIp, client.IpAddress);
        }

        var rawNewToken = tokenService.GenerateRefreshToken();
        var newToken = new RefreshToken
        {
            UserId = current.UserId,
            TokenHash = tokenService.HashRefreshToken(rawNewToken),
            FamilyId = current.FamilyId,
            SessionStartedAt = current.SessionStartedAt,
            CreatedAt = now,
            // Sliding lifetime, but never beyond the absolute session limit.
            ExpiresAt = Min(now.AddDays(_jwt.RefreshTokenDays), current.SessionExpiresAt),
            SessionExpiresAt = current.SessionExpiresAt,
            IsPersistent = current.IsPersistent,
            CreatedByIp = client.IpAddress,
            UserAgent = client.UserAgent,
        };

        if (!await authRepository.TryRotateRefreshTokenAsync(current.Id, newToken, ct))
        {
            // Another request rotated this token between our read and our write: same token used twice.
            await HandleTokenReuseAsync(current, client, now, ct);
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, InvalidRefreshToken);
        }

        return ServiceResult<AuthSession>.Success(CreateSession(current.User, newToken, rawNewToken));
    }

    // ---------------------------------------------------------------- Logout

    public async Task LogoutAsync(string? refreshToken, int? userId, string? sessionId, bool allDevices, CancellationToken ct = default)
    {
        var now = UtcNow();

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var token = await authRepository.GetRefreshTokenByHashAsync(tokenService.HashRefreshToken(refreshToken), ct);
            if (token is not null)
            {
                var isActive = token.RevokedAt is null && token.ExpiresAt > now;

                if (isActive)
                {
                    await EndSessionsAsync(token.UserId, token.FamilyId, allDevices, now, ct);
                }
                else if (token.RevokedReason == RefreshTokenRevokeReasons.Rotated)
                {
                    await HandleTokenReuseAsync(token, new ClientInfo(null, null), now, ct);
                }

                return;
            }
        }

        // No usable cookie: fall back to the (already validated) access token claims.
        if (userId is not null && !string.IsNullOrEmpty(sessionId))
        {
            await EndSessionsAsync(userId.Value, sessionId, allDevices, now, ct);
        }
    }

    // ---------------------------------------------------------------- Sessions

    public async Task<IReadOnlyList<SessionDto>> GetSessionsAsync(int userId, string currentSessionId, CancellationToken ct = default)
    {
        var tokens = await authRepository.GetActiveSessionTokensAsync(userId, UtcNow(), ct);

        return tokens
            .Select(t => new SessionDto(
                SessionId: t.FamilyId,
                StartedAt: t.SessionStartedAt,
                LastActiveAt: t.CreatedAt,
                ExpiresAt: t.ExpiresAt,
                IpAddress: t.CreatedByIp,
                UserAgent: t.UserAgent,
                IsCurrent: t.FamilyId == currentSessionId))
            .ToList();
    }

    public async Task<bool> RevokeSessionAsync(int userId, string sessionId, CancellationToken ct = default)
    {
        var count = await authRepository.RevokeUserSessionAsync(userId, sessionId, UtcNow(), RefreshTokenRevokeReasons.SessionRevoked, ct);

        if (count > 0)
        {
            logger.LogInformation("User {UserId} revoked session {SessionId}.", userId, sessionId);
        }

        return count > 0;
    }

    // ---------------------------------------------------------------- Change password

    public async Task<ServiceResult<AuthSession>> ChangePasswordAsync(int userId, string sessionId, ChangePasswordRequest request, ClientInfo client, CancellationToken ct = default)
    {
        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Validation,
                "The new password must be different from the current password.");
        }

        var user = await authRepository.GetUserByIdAsync(userId, ct);
        if (user is null)
        {
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Unauthorized, "User not found.");
        }

        if (passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Failed password change for user {UserId} from {IpAddress}: wrong current password.", userId, client.IpAddress);

            // 400, not 401: a 401 would make clients think the access token expired and trigger a refresh loop.
            return ServiceResult<AuthSession>.Failure(ServiceErrorType.Validation, "Current password is incorrect.");
        }

        var now = UtcNow();

        // The replacement session keeps the "remember me" choice of the session that changed the password.
        var currentSession = (await authRepository.GetActiveSessionTokensAsync(user.Id, now, ct))
            .FirstOrDefault(t => t.FamilyId == sessionId);
        var (refreshToken, rawRefreshToken) = CreateNewSessionToken(user.Id, client, now, currentSession?.IsPersistent ?? false);

        // Password update + revocation of every session (including stolen ones) + new session for this device, atomically.
        await authRepository.ChangePasswordAsync(user.Id, passwordHasher.HashPassword(user, request.NewPassword), now, refreshToken, ct);

        logger.LogInformation("User {UserId} changed password: all sessions revoked, new session {SessionId}.", user.Id, refreshToken.FamilyId);

        return ServiceResult<AuthSession>.Success(CreateSession(user, refreshToken, rawRefreshToken));
    }

    // ---------------------------------------------------------------- Forgot / reset password

    public async Task<ServiceResult<bool>> ForgotPasswordAsync(ForgotPasswordRequest request, ClientInfo client, CancellationToken ct = default)
    {
        var user = await authRepository.GetUserByEmailAsync(NormalizeEmail(request.Email), ct);
        if (user is null)
        {
            logger.LogInformation("Password reset requested for an unknown email from {IpAddress}.", client.IpAddress);
            return ServiceResult<bool>.Failure(ServiceErrorType.NotFound, UnknownResetEmail);
        }

        var now = UtcNow();

        var lastRequest = await authRepository.GetLastPasswordResetRequestAsync(user.Id, ct);
        if (lastRequest is not null && now - lastRequest.Value < ResetEmailCooldown)
        {
            logger.LogInformation("Password reset for user {UserId} skipped: requested again within a minute.", user.Id);
            return ServiceResult<bool>.Success(true);
        }

        var rawToken = tokenService.GenerateRefreshToken();
        await authRepository.ReplacePasswordResetTokenAsync(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = tokenService.HashRefreshToken(rawToken),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(_passwordReset.TokenMinutes),
            CreatedByIp = client.IpAddress,
        }, ct);

        var link = $"{_passwordReset.ResetUrl}?token={Uri.EscapeDataString(rawToken)}";

        if (emailQueue.TryEnqueue(CreatePasswordResetEmail(user, link)))
        {
            logger.LogInformation("Password reset link queued for user {UserId}.", user.Id);
        }
        else
        {
            logger.LogError("Password reset email for user {UserId} dropped: the email queue is full.", user.Id);
        }

        return ServiceResult<bool>.Success(true);
    }

    public async Task<ServiceResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var now = UtcNow();
        var token = await authRepository.GetPasswordResetTokenByHashAsync(tokenService.HashRefreshToken(request.Token), ct);

        if (token is null || token.UsedAt is not null || token.ExpiresAt <= now)
        {
            return ServiceResult<bool>.Failure(ServiceErrorType.Validation, InvalidResetToken);
        }

        var user = await authRepository.GetUserByIdAsync(token.UserId, ct);
        if (user is null)
        {
            return ServiceResult<bool>.Failure(ServiceErrorType.Validation, InvalidResetToken);
        }

        var passwordHash = passwordHasher.HashPassword(user, request.NewPassword);
        if (!await authRepository.TryResetPasswordAsync(token.Id, user.Id, passwordHash, now, ct))
        {
            return ServiceResult<bool>.Failure(ServiceErrorType.Validation, InvalidResetToken);
        }

        logger.LogInformation("User {UserId} reset their password: all sessions revoked.", user.Id);
        return ServiceResult<bool>.Success(true);
    }

    public Task<bool> IsSessionActiveAsync(int userId, string sessionId, CancellationToken ct = default) =>
        authRepository.IsSessionActiveAsync(userId, sessionId, UtcNow(), ct);

    // ---------------------------------------------------------------- Helpers

    /// <summary>First refresh token of a brand-new session (new family id).</summary>
    private (RefreshToken Token, string RawToken) CreateNewSessionToken(int userId, ClientInfo client, DateTime now, bool isPersistent)
    {
        var rawToken = tokenService.GenerateRefreshToken();
        var sessionExpiresAt = isPersistent
            ? now.AddDays(_jwt.SessionLifetimeDays)
            : now.AddHours(_jwt.NonPersistentSessionHours);
        var token = new RefreshToken
        {
            UserId = userId,
            TokenHash = tokenService.HashRefreshToken(rawToken),
            FamilyId = Guid.NewGuid().ToString("N"),
            SessionStartedAt = now,
            CreatedAt = now,
            ExpiresAt = Min(now.AddDays(_jwt.RefreshTokenDays), sessionExpiresAt),
            SessionExpiresAt = sessionExpiresAt,
            IsPersistent = isPersistent,
            CreatedByIp = client.IpAddress,
            UserAgent = client.UserAgent,
        };

        return (token, rawToken);
    }

    private async Task EndSessionsAsync(int userId, string familyId, bool allDevices, DateTime now, CancellationToken ct)
    {
        if (allDevices)
        {
            var count = await authRepository.RevokeAllUserTokensAsync(userId, now, RefreshTokenRevokeReasons.LogoutAllDevices, ct);
            logger.LogInformation("User {UserId} logged out from all devices ({Count} token(s) revoked).", userId, count);
        }
        else
        {
            await authRepository.RevokeTokenFamilyAsync(familyId, now, RefreshTokenRevokeReasons.Logout, ct);
            logger.LogInformation("User {UserId} logged out (session {SessionId}).", userId, familyId);
        }
    }

    private async Task HandleTokenReuseAsync(RefreshToken reusedToken, ClientInfo client, DateTime now, CancellationToken ct)
    {
        // A rotated token came back: either an attacker or the real user is replaying a stolen copy.
        // We cannot tell which, so kill the whole session; both parties must log in again.
        var count = await authRepository.RevokeTokenFamilyAsync(reusedToken.FamilyId, now, RefreshTokenRevokeReasons.ReuseDetected, ct);

        logger.LogWarning(
            "SECURITY: refresh token reuse detected for user {UserId}, session {SessionId}, from IP {IpAddress}. {Count} token(s) revoked.",
            reusedToken.UserId, reusedToken.FamilyId, client.IpAddress, count);
    }

    private AuthSession CreateSession(User user, RefreshToken refreshToken, string rawRefreshToken)
    {
        var roles = user.UserRoles.Select(ur => ur.Role.Code).ToList();
        var accessToken = tokenService.CreateAccessToken(user, roles, refreshToken.FamilyId);

        var response = new AuthResponse(
            AccessToken: accessToken.Token,
            TokenType: "Bearer",
            ExpiresIn: (int)Math.Max(0, (accessToken.ExpiresAt - UtcNow()).TotalSeconds),
            ExpiresAt: accessToken.ExpiresAt,
            User: ToDto(user, roles));

        return new AuthSession(response, rawRefreshToken, refreshToken.ExpiresAt, refreshToken.IsPersistent);
    }

    private EmailMessage CreatePasswordResetEmail(User user, string link)
    {
        var minutes = _passwordReset.TokenMinutes;

        var text =
            $"Hello {user.FullName},\n\n" +
            "We received a request to reset the password of your account. Open this link to choose a new password:\n\n" +
            $"{link}\n\n" +
            $"The link expires in {minutes} minutes and works only once.\n" +
            "If you did not ask for this, ignore this email: your password will not change.";

        var html =
            $"<p>Hello {WebUtility.HtmlEncode(user.FullName)},</p>" +
            "<p>We received a request to reset the password of your account.</p>" +
            $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">Choose a new password</a></p>" +
            $"<p>The link expires in {minutes} minutes and works only once.</p>" +
            "<p>If you did not ask for this, ignore this email: your password will not change.</p>";

        return new EmailMessage(user.Email, "Reset your password", text, html);
    }

    private string GetDummyPasswordHash() =>
        _dummyPasswordHash ??= passwordHasher.HashPassword(new User(), Guid.NewGuid().ToString());

    private static UserDto ToDto(User user, IReadOnlyList<string> roles) =>
        new(user.Id, user.FullName, user.Email, user.PhoneNumber, user.ImgProfile, roles);

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static bool IsValidImageReference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        value = value.Trim();

        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute) && !value.StartsWith('/'))
        {
            return absolute.Scheme == Uri.UriSchemeHttps || absolute.Scheme == Uri.UriSchemeHttp;
        }

        // Relative path: no scheme (blocks javascript:, data:, ...) and no protocol-relative "//host".
        return !value.Contains(':') && !value.StartsWith("//", StringComparison.Ordinal);
    }

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
