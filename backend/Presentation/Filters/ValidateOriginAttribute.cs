using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Presentation.Settings;

namespace Presentation.Filters;

/// <summary>
/// CSRF protection for cookie-authenticated endpoints (refresh/logout).
/// Browsers always send an Origin header on cross-origin POSTs; we reject any origin that is neither
/// this API itself nor listed in Cors:AllowedOrigins. Non-browser clients (mobile apps, Postman, curl)
/// send no Origin and are not exposed to CSRF, so they pass.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ValidateOriginAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;

        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
        {
            return;
        }

        var origin = request.Headers.Origin.ToString();

        if (string.IsNullOrEmpty(origin))
        {
            // No Origin: use Fetch Metadata as a fallback signal from browsers.
            if (string.Equals(request.Headers["Sec-Fetch-Site"], "cross-site", StringComparison.OrdinalIgnoreCase))
            {
                Reject(context);
            }

            return;
        }

        var self = $"{request.Scheme}://{request.Host}";
        if (string.Equals(origin, self, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var allowed = context.HttpContext.RequestServices.GetRequiredService<IOptions<CorsSettings>>().Value.AllowedOrigins;
        if (allowed.Any(a => string.Equals(a.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        Reject(context);
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }

    private static void Reject(ResourceExecutingContext context)
    {
        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Detail = "Request origin is not allowed.",
        })
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };
    }
}
