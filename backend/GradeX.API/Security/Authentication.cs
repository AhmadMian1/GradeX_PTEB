using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace GradeX.API.Security;

public static class RateLimitPolicies
{
    public const string Auth = "auth";
}

public static class AuthenticationSetup
{
    public static IServiceCollection AddGradeXAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<SecurityOptions>, TimeProvider>((jwt, security, clock) =>
            {
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = TokenService.ValidationParameters(security.Value, TokenService.AccessAudience, clock);
                jwt.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var services = context.HttpContext.RequestServices;
                        var valid = Guid.TryParse(context.Principal!.FindFirst(JwtRegisteredClaimNames.Sid)?.Value, out var sessionId)
                            && await services.GetRequiredService<CurrentUser>().TryLoadAsync(
                                services.GetRequiredService<IApplicationDbContext>(), sessionId,
                                clock.GetUtcNow().UtcDateTime, context.HttpContext.RequestAborted);
                        if (!valid) context.Fail("The session has ended.");
                    }
                };
            });

        // Every endpoint needs a valid session unless it explicitly opts out with [AllowAnonymous].
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        return services;
    }
}

/// <summary>Allows callers holding at least one of the given permissions. Repeat the attribute to require several.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(params string[] anyOf) : AuthorizeAttribute, IAuthorizationRequirement, IAuthorizationRequirementData
{
    public IReadOnlyList<string> AnyOf { get; } = anyOf;
    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [this];
}

public sealed class PermissionHandler(ICurrentUser currentUser) : AuthorizationHandler<HasPermissionAttribute>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, HasPermissionAttribute requirement)
    {
        if (requirement.AnyOf.Any(currentUser.Permissions.Contains)) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
