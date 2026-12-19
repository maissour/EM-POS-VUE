# Backend: .NET 10 Web API with JWT authentication

A layered ASP.NET Core Web API (.NET 10) using SQLite and JWT authentication with refresh-token rotation and reuse detection.

## Solution structure

```
backend/
├── Backend.sln
├── nuget.config            ← restores only from nuget.org (same result on every PC)
├── dotnet-tools.json       ← pins dotnet-ef 10.0.15 for this solution
│
├── Presentation/           ← startup project (Web API)
│   ├── Program.cs
│   ├── Controllers/AuthController.cs     register / login / refresh / logout / sessions / change-password
│   ├── Extensions/SecurityExtensions.cs  JWT bearer, rate limiting, CORS
│   ├── Filters/ValidateOriginAttribute.cs CSRF protection (Origin check)
│   ├── Middleware/SecurityHeadersMiddleware.cs
│   ├── OpenApi/BearerSecuritySchemeTransformer.cs
│   ├── Settings/           cookie, CORS and rate-limit settings classes
│   ├── appsettings.json / appsettings.Development.json
│   ├── Presentation.http   ready-to-run requests
│   └── app.db              SQLite database (created by `dotnet ef database update`)
│
├── Service/                ← business logic
│   ├── Interface/          IAuthService, ITokenService
│   ├── Application/        AuthService, TokenService
│   ├── DTOs/               request/response records, ServiceResult
│   ├── Settings/JwtSettings.cs
│   └── DependencyInjection.cs   AddServices()
│
├── Repository/             ← data access (EF Core + SQLite)
│   ├── Data/ApplicationDbContext.cs
│   ├── Interface/IAuthRepository.cs
│   ├── AuthRepository.cs
│   ├── Migrations/
│   └── DependencyInjection.cs   AddRepository()
│
└── Domain/                 ← table models
    └── Models/             User, Role, UserRole, RefreshToken
```

Project references: `Presentation → Service → Repository → Domain`.

## Moving the project to another PC (USB)

1. Copy the whole `backend` folder. You can skip the `bin` and `obj` folders: they are rebuilt automatically.
2. On the new PC, install the **.NET 10 SDK** (https://dotnet.microsoft.com/download/dotnet/10.0). Use Visual Studio 2026, VS Code with C# Dev Kit, or Rider.
3. Open a terminal in the `backend` folder and run:

```powershell
dotnet tool restore
```

```powershell
dotnet restore
```

```powershell
dotnet ef database update --project Repository --startup-project Presentation
```

```powershell
dotnet dev-certs https --trust
```

```powershell
dotnet run --project Presentation --launch-profile https
```

4. Open **https://localhost:7296/scalar** to see the interactive API documentation.

`dotnet tool restore` installs the exact `dotnet-ef` version this solution needs (10.0.15) locally, so it doesn't matter which version is installed globally on the new PC.

## Database and migrations

- Connection string: `ConnectionStrings:DefaultConnection` = `Data Source=app.db` in `Presentation/appsettings.json`.
- A relative path is resolved against the `Presentation` folder, so the app and the EF tools always use `Presentation/app.db`.
- Migrations live in the **Repository** project (where `ApplicationDbContext` is).

To add a table:

1. Create the model in `Domain/Models`.
2. Add a `DbSet<YourModel>` (and any configuration) in `Repository/Data/ApplicationDbContext.cs`.
3. Create and apply the migration:

```powershell
dotnet ef migrations add AddYourTable --project Repository --startup-project Presentation
```

```powershell
dotnet ef database update --project Repository --startup-project Presentation
```

Using the Visual Studio Package Manager Console instead: set **Default project = Repository** and **Startup project = Presentation**, then run `Add-Migration AddYourTable` and `Update-Database`.

Tables: `Users`, `Roles`, `UserRoles`, `RefreshTokens`, `PasswordResetTokens`. The roles `ADMIN` (Id 1) and `USER` (Id 2) are seeded by the first migration, `SUPERADMIN` (Id 3) by `AddSuperAdminRole`. The first account of an empty database gets `SUPERADMIN`; accounts created after that get `USER`. Only `ADMIN` and `SUPERADMIN` may create accounts (Settings > Create user); only `SUPERADMIN` sees and edits the list of users (Settings > Users). To give someone a role, insert a row into `UserRoles` (UserId = the user's id, RoleId = 1 for ADMIN or 3 for SUPERADMIN), for example with DB Browser for SQLite. The new role is in their token after they sign in again.

## Endpoints (`AuthController`)

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/api/auth/register` | ADMIN or SUPERADMIN | Creates an account (role USER). Optional `nationalIdentityNumber`: 18 digits (spaces and dashes ignored), unique. Returns `201` + user; `400`/`409` with `errors.NationalIdentityNumber` when the NIN is invalid or taken; `401` when not signed in, `403` for other roles. Exception: the first account of an empty database is created without sign-in and gets SUPERADMIN. |
| GET | `/api/users` | SUPERADMIN | Every user (id, full name, email, phone, national ID number, roles highest first), by name. `401` when not signed in, `403` for other roles. |
| GET | `/api/users/{id}` | SUPERADMIN | One user. `404` when unknown. |
| PUT | `/api/users/{id}` | SUPERADMIN | Replaces full name, email, phone, national ID number and role (the user ends up with exactly that one role; the password is not changed). `400`; `404`; `409` with `errors.Email`, `errors.NationalIdentityNumber` or `errors.Role` (the last SUPERADMIN cannot be demoted). A new role is in the user's token from their next token refresh. |
| POST | `/api/auth/login` | none | Body `{ "email", "password", "rememberMe" }`. Returns the access token in the body and sets the refresh-token cookie. |
| POST | `/api/auth/refresh` | refresh cookie | Rotates the refresh token and returns a new access token. |
| POST | `/api/auth/logout` | refresh cookie and/or bearer | Ends the session. `?allDevices=true` ends every session of the user. |
| GET | `/api/auth/sessions` | bearer | Lists the user's active sessions (one per device/browser). The calling one has `isCurrent: true`. |
| DELETE | `/api/auth/sessions/{sessionId}` | bearer | Ends one of the user's sessions (e.g. a lost phone). `204`, or `404` if it isn't one of the user's active sessions. |
| POST | `/api/auth/forgot-password` | none | Body `{ "email" }`. Emails a one-time reset link: `202`, or `404` when no account uses the email. One email per account per minute. |
| POST | `/api/auth/reset-password` | none | Body `{ "token", "newPassword" }`. Sets the new password, ends **all** sessions. `204`, or `400` if the link is invalid, used or expired. |
| POST | `/api/auth/change-password` | bearer | Changes the password, ends **all** sessions, then starts a new session for this device: returns a new access token and sets a new cookie. |

Sessions response:

```json
[
  {
    "sessionId": "82b6643099a0472583dd65c5480cb713",
    "startedAt": "2026-11-22T16:08:43Z",
    "lastActiveAt": "2026-11-22T17:30:12Z",
    "expiresAt": "2026-11-29T17:30:12Z",
    "ipAddress": "::1",
    "userAgent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ...",
    "isCurrent": true
  }
]
```

`lastActiveAt` is the last login or refresh. `expiresAt` is when the session ends if it isn't refreshed (never later than the 30-day absolute limit).

Change-password body: `{ "currentPassword": "...", "newPassword": "..." }`. A wrong current password returns `400`, not `401`, so frontends don't mistake it for an expired token and loop on refresh.

Login `rememberMe` (default `false`): when `true`, the refresh cookie has an expiry date and survives a browser restart (up to `SessionLifetimeDays`). When `false`, it is a browser-session cookie and the server ends the session after `NonPersistentSessionHours`. Refreshes and password changes keep the choice made at login.

Login response:

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "tokenType": "Bearer",
  "expiresIn": 900,
  "expiresAt": "2026-11-22T16:23:43Z",
  "user": { "id": 1, "fullName": "Jane Doe", "email": "jane@example.com", "phoneNumber": null, "imgProfile": null, "roles": ["USER"] }
}
```

## How the security works (mapped to jwt.txt)

| Requirement | Implementation |
|---|---|
| Store the refresh token safely | `HttpOnly`, `Secure`, `SameSite=Strict` cookie named `__Secure-refresh_token`, limited to `Path=/api/auth`. It is never in the response body, so JavaScript can't read it. |
| Access token in memory only | Returned in the JSON body. Short-lived (15 min), signed HS256. |
| Refresh token rotation | Every `/refresh` revokes the old token and issues a new one, atomically, so two parallel requests can't both succeed. |
| Reuse detection | Presenting an already-rotated token revokes the **whole token family (session)** and logs a `SECURITY:` warning. The thief and the victim both have to log in again. |
| Server-side, hashed storage | `RefreshTokens` table: user id, SHA-256 hash, family/session id, expiry, absolute session expiry, revoked status and reason, IP, user-agent. |
| Revocation | Logout revokes the session. **Access tokens are also rejected immediately**: every request checks that the token's session (`sid` claim) is still active. |
| Context binding (soft) | IP and user-agent are stored. A user-agent change on refresh is logged as a risk signal but not blocked. |
| Absolute session limit | Rotation can't extend a session past 30 days (`SessionLifetimeDays`). |
| CSRF on the refresh endpoint | SameSite cookie, plus an Origin / `Sec-Fetch-Site` check: only this API's own origin and `Cors:AllowedOrigins` are accepted. |
| Rate limiting | Per IP (configurable): login/register/change-password 10/min, refresh/logout/sessions 30/min. Returns `429` with `Retry-After`. |
| HTTPS / HSTS | HTTPS redirection everywhere; HSTS outside Development; the cookie is `Secure`. |
| CSP and security headers | `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`, `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`. Auth responses are `Cache-Control: no-store`. |
| See and revoke active sessions | `GET /api/auth/sessions` and `DELETE /api/auth/sessions/{id}`. Revoking a session also rejects its access tokens immediately. |
| Password reset | Random 512-bit one-time token, stored as a SHA-256 hash, valid 30 minutes, only the newest link works. Using it revokes every session. Unknown emails get a `404` (this reveals which emails are registered; the per-IP rate limit keeps probing slow). |
| Revoke all on password change | `POST /api/auth/change-password` updates the hash and revokes every session in one transaction, then gives only the calling device a fresh session. |
| Logout of all devices | `POST /api/auth/logout?allDevices=true`. |

Also included:

- **Passwords:** ASP.NET Core Identity `PasswordHasher` (PBKDF2-HMAC-SHA512, 210,000 iterations), upgraded automatically on login if the settings get stronger.
- **No user enumeration at login:** an unknown email and a wrong password give the same message in roughly the same time. (Forgot password does say when an email is unknown, by design.)
- **Token validation:** issuer, audience, lifetime and signature are all checked. Only HS256 is accepted (this blocks `alg: none` and algorithm-confusion attacks), with a 30-second clock skew.
- **Startup checks:** the app won't start if the signing key is missing or shorter than 64 characters.
- **Secure by default:** every endpoint requires a valid access token unless it is marked `[AllowAnonymous]`.

## Protecting your own controllers

Because of the fallback policy, new controllers are **protected automatically**:

```csharp
[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    [HttpGet]                                     // any logged-in user
    public IActionResult Get() => Ok();

    [HttpDelete("{id}")]
    [Authorize(Roles = RoleCodes.Admin)]          // ADMIN only (using Domain.Models)
    public IActionResult Delete(int id) => NoContent();

    [HttpGet("public")]
    [AllowAnonymous]                              // no token needed
    public IActionResult Public() => Ok();
}
```

Reading the current user: `User.FindFirstValue("sub")` gives the user id. `"email"`, `"name"` and `"role"` are also available.

## Frontend usage

- Call `login`, `refresh` and `logout` with `credentials: 'include'` (fetch) or `withCredentials: true` (axios/Angular) so the browser stores and sends the cookie.
- Keep the access token in a variable (memory). Never put it in `localStorage` or `sessionStorage`.
- On page load, call `/api/auth/refresh` to get an access token if the session is still alive.
- When a request returns `401`, call `/refresh` once and retry. Make sure only **one** refresh runs at a time (share a single in-flight promise). Two parallel refreshes with the same cookie look like token theft and end the session.
- Add your frontend's origin to `Cors:AllowedOrigins` (exact `scheme://host:port`, no trailing slash).
- `SameSite=Strict` works when the frontend and API are on the same site (for example `localhost` with different ports, or `app.example.com` and `api.example.com`). For a frontend on a different domain, set `RefreshTokenCookie:SameSite` to `None`; the Origin check then provides the CSRF protection.

## Configuration (`Presentation/appsettings.json`)

| Key | Default | Notes |
|---|---|---|
| `Jwt:Issuer` / `Jwt:Audience` | `Backend.Api` / `Backend.Client` | |
| `Jwt:SigningKey` | *(empty)* | Development key is in `appsettings.Development.json`. **Must be set for production.** |
| `Jwt:AccessTokenMinutes` | 15 | 1–60 |
| `Jwt:RefreshTokenDays` | 7 | lifetime of each refresh token |
| `Jwt:SessionLifetimeDays` | 30 | absolute session limit with "remember me" |
| `Jwt:NonPersistentSessionHours` | 24 | absolute session limit without "remember me" (1–168); the cookie is also deleted when the browser closes |
| `RefreshTokenCookie:Name` / `Path` / `SameSite` | `__Secure-refresh_token` / `/api/auth` / `Strict` | |
| `Cors:AllowedOrigins` | `[]` (dev: localhost 4200, 5173, 3000) | |
| `PasswordReset:ResetUrl` | *(empty)* (dev: `http://localhost:5173/reset-password`) | frontend page of the emailed link. **Required**: the app won't start without it. |
| `PasswordReset:TokenMinutes` | 30 | reset link lifetime (5–1440) |
| `Email:FromAddress` / `FromName` | *(empty)* / `Template` | sender of the emails |
| `Email:Smtp:Host` / `Port` / `EnableSsl` / `Username` / `Password` | *(empty)* / 587 / true | SMTP server. Empty host: emails are written to the console in Development, and not sent elsewhere. Set the password with `Email__Smtp__Password`, never in the file. |
| `RateLimiting:AuthPermitLimit` | 10 | login, register, forgot/reset/change-password per window per IP |
| `RateLimiting:RefreshPermitLimit` | 30 | refresh, logout, sessions per window per IP |
| `RateLimiting:WindowSeconds` | 60 | |

## Before going to production

1. **Generate a new signing key** and set it as an environment variable (never commit it):

```powershell
$b = New-Object byte[] 64; [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

   Then set `Jwt__SigningKey=<the value>` in the server's environment (IIS app pool, Azure App Settings, Docker `-e`, etc.). The key in `appsettings.Development.json` is for development only.

2. Set `Cors:AllowedOrigins` to your real frontend URL(s).
3. Behind a reverse proxy (nginx, a load balancer), configure `ForwardedHeaders` with your proxy's IP. Otherwise the rate limiter and logs see the proxy's IP instead of the client's. IIS in-process hosting doesn't need this.
4. SQLite is fine for development. To move to SQL Server or PostgreSQL later, change `UseSqlite` in `Repository/DependencyInjection.cs` and the provider package, then recreate the migrations.
