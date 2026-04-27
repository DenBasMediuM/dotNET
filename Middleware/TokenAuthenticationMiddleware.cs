namespace UserManagementAPI.Middleware;

public class TokenAuthenticationMiddleware
{
    private const string AuthorizationHeader = "Authorization";
    private readonly RequestDelegate _next;
    private readonly ILogger<TokenAuthenticationMiddleware> _logger;
    private readonly string _validToken;

    public TokenAuthenticationMiddleware(
        RequestDelegate next,
        ILogger<TokenAuthenticationMiddleware> logger,
        IConfiguration configuration)
    {
        _next = next;
        _logger = logger;
        _validToken = configuration["Authentication:Token"] ?? "techhive-api-token";
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsAnonymousPath(context.Request.Path))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(AuthorizationHeader, out var authHeader))
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        var bearerValue = authHeader.ToString();
        if (!bearerValue.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        var providedToken = bearerValue["Bearer ".Length..].Trim();
        if (!string.Equals(providedToken, _validToken, StringComparison.Ordinal))
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        await _next(context);
    }

    private static bool IsAnonymousPath(PathString requestPath)
    {
        return requestPath.StartsWithSegments("/openapi", StringComparison.OrdinalIgnoreCase);
    }

    private async Task WriteUnauthorizedAsync(HttpContext context)
    {
        _logger.LogWarning(
            "HTTP {Method} {Path} responded {StatusCode} (unauthorized)",
            context.Request.Method,
            context.Request.Path,
            StatusCodes.Status401Unauthorized);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized" });
    }
}
