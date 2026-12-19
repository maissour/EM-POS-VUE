using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// The Home dashboard: the day at a glance, computed from the recorded sales, products and client
/// accounts. Signed-in users only; read-only.
/// </summary>
[ApiController]
[Route("api/home")]
[Authorize]
[RequestSizeLimit(64 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class HomeController(IHomeService homeService) : ControllerBase
{
    /// <summary>
    /// Today's and yesterday's figures, the last 7 days, low stock, best sellers, client debts and
    /// today's latest sales. Zeros and empty lists while nothing has been sold.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<HomeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await homeService.GetAsync(ct));
}
