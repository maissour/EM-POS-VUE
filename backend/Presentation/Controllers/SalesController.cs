using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// Sales at the till, refunds, and clients' credit accounts. Signed-in users only; the signed-in user
/// is recorded as the cashier. There is no edit or delete: a sale given back is refunded.
/// </summary>
[ApiController]
[Route("api/sales")]
[Authorize]
[RequestSizeLimit(512 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class SalesController(ISalesService salesService) : ControllerBase
{
    /// <summary>Sales made between <paramref name="from"/> and <paramref name="to"/> (ISO 8601; both optional), newest first.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SaleDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct) =>
        Ok(await salesService.GetAllAsync(from, to, ct));

    /// <summary>One sale.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<SaleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await salesService.GetByIdAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>
    /// A sale paid at the till: it gets the next ticket number of the day and its units leave the stock.
    /// 400 for cash below the total or a credit sale not allowed; 404 for an unknown client or product.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<SaleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateSaleRequest request, CancellationToken ct)
    {
        if (CurrentCashier() is not { } cashier)
        {
            return Unauthorized();
        }

        var result = await salesService.CreateAsync(request, cashier, ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : ToProblem(result.Error);
    }

    /// <summary>The client gives everything back: the units go back into stock. 409 when already refunded.</summary>
    [HttpPost("{id:int}/refund")]
    [ProducesResponseType<SaleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refund(int id, CancellationToken ct)
    {
        var result = await salesService.RefundAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>Credit sales and payments of every client (or of <paramref name="clientId"/>), oldest first.</summary>
    [HttpGet("client-entries")]
    [ProducesResponseType<IReadOnlyList<ClientAccountEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetClientEntries([FromQuery] int? clientId, CancellationToken ct) =>
        Ok(await salesService.GetClientEntriesAsync(clientId, ct));

    /// <summary>A client pays against their credit account. 400 when more than they owe.</summary>
    [HttpPost("client-payments")]
    [ProducesResponseType<ClientAccountEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> PayClient([FromBody] ClientPaymentRequest request, CancellationToken ct)
    {
        if (CurrentCashier() is not { } cashier)
        {
            return Unauthorized();
        }

        var result = await salesService.PayClientAsync(request, cashier, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>The signed-in user (the access token's sub and name claims), or null.</summary>
    private Cashier? CurrentCashier()
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(sub, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return null;
        }

        var name = User.FindFirstValue(JwtRegisteredClaimNames.Name);
        return new Cashier(id, string.IsNullOrWhiteSpace(name) ? $"User {id}" : name);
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
