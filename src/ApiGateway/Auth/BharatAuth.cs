using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SharedLibrary.Security;
using SharedLibrary.Security.ServiceAuth;
using System.Security.Claims;

namespace ApiGateway.Auth;

/// <summary>
/// SEC.2 + SEC.5 — API Gateway authentication wiring.
///
///   • Validates Azure AD OIDC bearer tokens (config: <c>BHARAT_AUTH__AUTHORITY</c>,
///     <c>BHARAT_AUTH__AUDIENCE</c>).
///   • On success, derives <c>X-Bharat-User</c> + <c>X-Bharat-Roles</c> headers.
///   • Issues a short-lived HS256 service-JWT and stamps it onto every
///     downstream-proxied request as <c>X-Bharat-ServiceToken</c> (SEC.5).
/// </summary>
public static class BharatAuth
{
    public static IServiceCollection AddBharatGatewayAuth(
        this IServiceCollection services,
        IConfiguration config)
    {
        var authority = config["BHARAT_AUTH__AUTHORITY"] ?? string.Empty;
        var audience  = config["BHARAT_AUTH__AUDIENCE"]  ?? string.Empty;
        var requireHttps = string.Equals(config["BHARAT_AUTH__REQUIRE_HTTPS"], "true",
            StringComparison.OrdinalIgnoreCase);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = string.IsNullOrWhiteSpace(authority) ? null : authority;
                options.Audience  = string.IsNullOrWhiteSpace(audience) ? null : audience;
                options.RequireHttpsMetadata = requireHttps;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = !string.IsNullOrWhiteSpace(authority),
                    ValidateAudience = !string.IsNullOrWhiteSpace(audience),
                    ValidateLifetime = true,
                    RoleClaimType = "roles",
                    NameClaimType = "preferred_username",
                };
            });

        services.AddAuthorization(options =>
        {
            foreach (var role in BharatRoles.All)
            {
                options.AddPolicy($"role:{role}", p => p.RequireRole(role));
            }
        });

        // SEC.5 — service-token issuer.
        var serviceAuth = new ServiceAuthOptions
        {
            SigningKey      = config["BHARAT_SERVICEAUTH__SIGNING_KEY"] ?? string.Empty,
            Issuer          = config["BHARAT_SERVICEAUTH__ISSUER"]      ?? "bharat.gateway",
            Audience        = "bharat.services",
            LifetimeSeconds = int.TryParse(config["BHARAT_SERVICEAUTH__LIFETIME_SECONDS"], out var s) ? s : 120,
        };
        services.AddSingleton(serviceAuth);
        services.AddSingleton<ServiceTokenIssuer>();

        return services;
    }

    /// <summary>
    /// Stamp <c>X-Bharat-User</c>, <c>X-Bharat-Roles</c>, and
    /// <c>X-Bharat-ServiceToken</c> onto every authenticated request just
    /// before Ocelot proxies it downstream.
    /// </summary>
    public static IApplicationBuilder UseBharatDownstreamHeaders(this IApplicationBuilder app)
    {
        return app.Use(async (ctx, next) =>
        {
            if (ctx.User?.Identity?.IsAuthenticated == true)
            {
                var user = ctx.User.Identity.Name
                           ?? ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                           ?? "unknown";
                var roles = ctx.User.FindAll(ClaimTypes.Role).Select(c => c.Value)
                            .Concat(ctx.User.FindAll("roles").Select(c => c.Value))
                            .Distinct()
                            .ToArray();

                // P1.6 — propagate tenant id from Azure AD `tid` claim or
                // custom `tenant_id` claim, whichever is present.
                var tenantId = ctx.User.FindFirst("tid")?.Value
                               ?? ctx.User.FindFirst("tenant_id")?.Value
                               ?? string.Empty;

                ctx.Request.Headers[BharatAuthHeaders.User] = user;
                ctx.Request.Headers[BharatAuthHeaders.Roles] = string.Join(',', roles);
                if (!string.IsNullOrWhiteSpace(tenantId))
                {
                    ctx.Request.Headers[BharatAuthHeaders.Tenant] = tenantId;
                }

                var issuer = ctx.RequestServices.GetService<ServiceTokenIssuer>();
                if (issuer is not null)
                {
                    var token = issuer.Issue("apigateway", user, roles, tenantId);
                    ctx.Request.Headers[BharatAuthHeaders.ServiceToken] = token;
                }
            }
            await next();
        });
    }
}
