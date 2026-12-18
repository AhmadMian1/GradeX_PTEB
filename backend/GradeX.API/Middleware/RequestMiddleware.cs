using GradeX.Infrastructure.Security;

namespace GradeX.API.Middleware;

/// <summary>Captures the caller's address and browser for sessions and the audit trail.</summary>
public sealed class RequestContextMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context, CurrentUser currentUser)
    {
        var address = context.Connection.RemoteIpAddress;
        currentUser.IpAddress = (address?.IsIPv4MappedToIPv6 == true ? address.MapToIPv4() : address)?.ToString();
        currentUser.UserAgent = context.Request.Headers.UserAgent.ToString() is { Length: > 0 } agent ? agent : null;
        return next(context);
    }
}

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        if (context.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";
        if (!context.Request.Path.StartsWithSegments("/swagger"))
            // Angular and Material set styles at run time, hence 'unsafe-inline' for styles only.
            headers.ContentSecurityPolicy =
                "default-src 'self'; img-src 'self' data: blob:; frame-src 'self' blob:; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
        return next(context);
    }
}
