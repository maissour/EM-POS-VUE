using Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// The shop's user accounts (Settings &gt; Users and Edit user). SUPERADMIN only: 401 when not signed in,
/// 403 for other roles. Accounts are created with POST /api/auth/register.
/// </summary>
/// <remarks>
/// A changed role is in the user's token from their next token refresh (the access token is short-lived).
/// </remarks>
[ApiController]
[Route("api/users")]
[Authorize(Roles = RoleCodes.SuperAdmin)]
[RequestSizeLimit(16 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class UsersController(IUsersService usersService) : ControllerBase
{
    /// <summary>Every user with their roles (highest first), by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UserListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        Ok(await usersService.GetAllAsync(ct));

    /// <summary>One user.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<UserListItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await usersService.GetByIdAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>
    /// Replaces the user's details and role (exactly one). 400 on bad data; 404; 409 when the email or the
    /// national identity number belongs to another user, or when it would leave no SUPERADMIN. Field
    /// errors come in "errors" (e.g. errors.Email), like model validation.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<UserListItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUserRequest request, CancellationToken ct)
    {
        var result = await usersService.UpdateAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    private ObjectResult ToProblem(ServiceError error)
    {
        var (status, title) = error.Type switch
        {
            ServiceErrorType.Validation => (StatusCodes.Status400BadRequest, "Bad Request"),
            ServiceErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ServiceErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            ServiceErrorType.NotFound => (StatusCodes.Status404NotFound, "Not Found"),
            ServiceErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            _ => (StatusCodes.Status400BadRequest, "Bad Request"),
        };

        // An error about one field: same shape as model validation, so the form shows it under that field.
        if (error.Field is not null)
        {
            var problem = new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [error.Field] = [error.Message],
            })
            {
                Status = status,
                Title = title,
                Detail = error.Message,
            };
            return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
        }

        return Problem(statusCode: status, title: title, detail: error.Message);
    }
}
