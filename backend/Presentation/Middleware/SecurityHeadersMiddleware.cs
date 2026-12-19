namespace Presentation.Middleware;

public static class SecurityHeadersMiddleware
{
    /// <summary>
    /// Adds defensive HTTP headers. The API only returns JSON, so the Content-Security-Policy forbids everything
    /// (no scripts, no framing). The development-only API reference UI (/scalar) needs scripts, so it is skipped.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            if (!context.Request.Path.StartsWithSegments("/scalar"))
            {
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            }

            await next(context);
        });
}
