using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// Clients of the store. Signed-in users only.
/// There is no delete yet: once sales and credit accounts are kept in the backend, they will point to clients.
/// </summary>
[ApiController]
[Route("api/clients")]
[Authorize]
[RequestSizeLimit(32 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class ClientController(IClientService clientService) : ControllerBase
{
    /// <summary>Every client, by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ClientDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        Ok(await clientService.GetAllAsync(ct));

    /// <summary>One client.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ClientDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await clientService.GetByIdAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>Creates a client. 409 when another client already uses the phone number.</summary>
    [HttpPost]
    [ProducesResponseType<ClientDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] SaveClientRequest request, CancellationToken ct)
    {
        var result = await clientService.CreateAsync(request, ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : ToProblem(result.Error);
    }

    /// <summary>Replaces every field of a client.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ClientDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(int id, [FromBody] SaveClientRequest request, CancellationToken ct)
    {
        var result = await clientService.UpdateAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    private ObjectResult ToProblem(ServiceError error)
    {
        var (status, title) = error.Type switch
        {
            ServiceErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ServiceErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            ServiceErrorType.NotFound => (StatusCodes.Status404NotFound, "Not Found"),
            _ => (StatusCodes.Status400BadRequest, "Bad Request"),
        };

        return Problem(statusCode: status, title: title, detail: error.Message);
    }
}
