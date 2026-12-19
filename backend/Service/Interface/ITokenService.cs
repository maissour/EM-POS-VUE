using Domain.Models;
using Service.DTOs;

namespace Service.Interface;

public interface ITokenService
{
    /// <summary>Creates a short-lived signed JWT (HS256) for the user and session.</summary>
    AccessToken CreateAccessToken(User user, IEnumerable<string> roles, string sessionId);

    /// <summary>Creates a new cryptographically random refresh token (512 bits, base64url).</summary>
    string GenerateRefreshToken();

    /// <summary>SHA-256 hash of a refresh token, as stored in the database.</summary>
    string HashRefreshToken(string refreshToken);
}
