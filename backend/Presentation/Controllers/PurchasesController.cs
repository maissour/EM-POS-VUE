using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// Purchases from suppliers. Signed-in users only.
/// There is no edit or delete: an order not delivered yet can be cancelled, and goods received
/// are in stock. Receiving goods (a purchase created as received, or an order marked received)
/// adds them to the products' stock.
/// </summary>
[ApiController]
[Route("api/purchases")]
[Authorize]
[RequestSizeLimit(512 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class PurchasesController(IPurchasesService purchasesService) : ControllerBase
{
    /// <summary>Every purchase with its lines, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PurchaseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        Ok(await purchasesService.GetAllAsync(ct));

    /// <summary>One purchase.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<PurchaseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await purchasesService.GetByIdAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>
    /// A new purchase: goods received now (they go into stock) or an order delivered later.
    /// 404 for an unknown supplier or product.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<PurchaseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseRequest request, CancellationToken ct)
    {
        var result = await purchasesService.CreateAsync(request, ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : ToProblem(result.Error);
    }

    /// <summary>The goods of an order arrived: they go into stock. 409 when it is not an open order.</summary>
    [HttpPost("{id:int}/receive")]
    [ProducesResponseType<PurchaseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Receive(int id, CancellationToken ct)
    {
        var result = await purchasesService.ReceiveAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>Cancels an order. 409 when it is not an open order or something was paid on it.</summary>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<PurchaseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var result = await purchasesService.CancelAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>Records a payment to the supplier on this purchase.</summary>
    [HttpPost("{id:int}/payments")]
    [ProducesResponseType<PurchaseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Pay(int id, [FromBody] PurchasePaymentRequest request, CancellationToken ct)
    {
        var result = await purchasesService.PayAsync(id, request, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>
    /// Pays a supplier: the amount settles its received purchases still owed, the oldest due first.
    /// Returns the purchases it changed.
    /// </summary>
    [HttpPost("supplier-payments")]
    [ProducesResponseType<IReadOnlyList<PurchaseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> PaySupplier([FromBody] SupplierPaymentRequest request, CancellationToken ct)
    {
        var result = await purchasesService.PaySupplierAsync(request, ct);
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
