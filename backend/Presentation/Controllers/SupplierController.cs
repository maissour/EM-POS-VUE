using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// Suppliers of the store. Signed-in users only.
/// There is no delete: a supplier the store stops working with is saved with isActive = false.
/// </summary>
[ApiController]
[Route("api/suppliers")]
[Authorize]
[RequestSizeLimit(32 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class SupplierController(ISupplierService supplierService) : ControllerBase
{
    /// <summary>Every supplier, active ones first, then by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SupplierDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        Ok(await supplierService.GetAllAsync(ct));

    /// <summary>One supplier.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<SupplierDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await supplierService.GetByIdAsync(id, ct);
        return result.Succeeded ? Ok(result.Value) : ToProblem(result.Error);
    }

    /// <summary>Creates a supplier. 409 when another supplier already uses the phone number.</summary>
    [HttpPost]
    [ProducesResponseType<SupplierDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] SaveSupplierRequest request, CancellationToken ct)
    {
        var result = await supplierService.CreateAsync(request, ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : ToProblem(result.Error);
    }

    /// <summary>Replaces every field of a supplier (also used to set it active or inactive).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<SupplierDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(int id, [FromBody] SaveSupplierRequest request, CancellationToken ct)
    {
        var result = await supplierService.UpdateAsync(id, request, ct);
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
