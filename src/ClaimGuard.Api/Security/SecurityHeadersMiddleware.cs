namespace ClaimGuard.Api.Security;

/// <summary>
/// Adds defensive HTTP response headers to every response (OWASP API8: security misconfiguration).
/// API responses are JSON, so their Content-Security-Policy blocks everything.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    /// <summary>
    /// Swagger UI (Development only) is an HTML page that needs its own scripts, styles and images.
    /// It still can't load anything from another origin or be framed.
    /// </summary>
    public const string SwaggerContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; frame-ancestors 'none'";

    public static readonly IReadOnlyDictionary<string, string> Headers = new Dictionary<string, string>
    {
        ["X-Content-Type-Options"] = "nosniff",
        ["X-Frame-Options"] = "DENY",
        ["Referrer-Policy"] = "no-referrer",
        ["Content-Security-Policy"] = ApiContentSecurityPolicy,
        ["Cross-Origin-Resource-Policy"] = "same-origin",
        ["Permissions-Policy"] = "geolocation=(), camera=(), microphone=()",
        ["Cache-Control"] = "no-store"
    };

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var isSwaggerUi = context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);

        context.Response.OnStarting(() =>
        {
            foreach (var (name, value) in Headers)
            {
                context.Response.Headers[name] = value;
            }

            if (isSwaggerUi)
            {
                context.Response.Headers.ContentSecurityPolicy = SwaggerContentSecurityPolicy;
            }

            // Don't advertise the server technology.
            context.Response.Headers.Remove("Server");
            context.Response.Headers.Remove("X-Powered-By");
            return Task.CompletedTask;
        });

        return next(context);
    }
}
