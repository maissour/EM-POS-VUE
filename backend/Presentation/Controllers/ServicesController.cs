using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// The Service page: the till (today's figures and checkout) and repair jobs. Signed-in users only; the
/// signed-in user is recorded as the cashier. Repair tickets are never deleted: they are cancelled.
/// </summary>
[ApiController]
[Route("api/services")]
[Authorize]
[RequestSizeLimit(512 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class ServicesController(IServicesService servicesService) : ControllerBase
{
    /// <summary>Today's figures for the till (next ticket, sales so far) and the open repairs. Zeros at first.</summary>
    [HttpGet("till")]
    [ProducesResponseType<TillDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetTill(CancellationToken ct) => Ok(await servicesService.GetTillAsync(ct));

    /// <summary>
    /// A sale paid at the till (same body and rules as POST /api/sales), returned with the till's figures
    /// after it. 400 for cash below the total or a credit sale not allowed; 404 for an unknown client or product.
    /// </summary>
    [HttpPost("checkout")]
    [ProducesResponseType<CheckoutDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Checkout([FromBody] CreateSaleRequest request, CancellationToken ct)
    {
        if (CurrentCashier() is not { } cashier)
        {
            return Unauthorized();
        }

        var result = await servicesService.CheckoutAsync(request, cashier, ct);
        return result.Succeeded
            ? Created($"/api/sales/{result.Value.Sale.Id}", result.Value)
            : ToProblem(result.Error);
    }

    /// <summary>Every repair ticket, newest first.</summary>
    [HttpGet("tickets")]
    [ProducesResponseType<IReadOnlyList<ServiceTicketDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetTickets(CancellationToken ct) => Ok(await servicesService.GetTicketsAsync(ct));

    /// <summary>One repair ticket.</summary>
    [HttpGet("tickets/{id:int}")]
    [ProducesResponseType<ServiceTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetTicket(int id, CancellationToken ct)
    {
        var result = await servicesService.GetTicketAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>A device left at the store: a new Waiting ticket. 404 for an unknown client.</summary>
    [HttpPost("tickets")]
    [ProducesResponseType<ServiceTicketDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateTicket([FromBody] SaveServiceTicketRequest request, CancellationToken ct)
    {
        if (CurrentCashier() is not { } cashier)
        {
            return Unauthorized();
        }

        var result = await servicesService.CreateTicketAsync(request, cashier, ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetTicket), new { id = result.Value.Id }, result.Value)
            : ToProblem(result.Error);
    }

    /// <summary>Changes an open ticket. 409 once delivered or cancelled.</summary>
    [HttpPut("tickets/{id:int}")]
    [ProducesResponseType<ServiceTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateTicket(int id, [FromBody] SaveServiceTicketRequest request, CancellationToken ct)
    {
        var result = await servicesService.UpdateTicketAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>Moves an open ticket to waiting, inProgress or ready. 409 once delivered or cancelled.</summary>
    [HttpPost("tickets/{id:int}/status")]
    [ProducesResponseType<ServiceTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SetStatus(int id, [FromBody] ServiceStatusRequest request, CancellationToken ct)
    {
        var result = await servicesService.SetStatusAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>
    /// The customer picks the device up and pays the price minus the deposit. 400 for cash below what is
    /// due; 409 once delivered or cancelled.
    /// </summary>
    [HttpPost("tickets/{id:int}/deliver")]
    [ProducesResponseType<ServiceTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Deliver(int id, [FromBody] DeliverServiceRequest request, CancellationToken ct)
    {
        if (CurrentCashier() is not { } cashier)
        {
            return Unauthorized();
        }

        var result = await servicesService.DeliverAsync(id, request, cashier, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>The customer takes the device back unrepaired; the deposit is given back. 409 once delivered or cancelled.</summary>
    [HttpPost("tickets/{id:int}/cancel")]
    [ProducesResponseType<ServiceTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var result = await servicesService.CancelAsync(id, ct);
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
