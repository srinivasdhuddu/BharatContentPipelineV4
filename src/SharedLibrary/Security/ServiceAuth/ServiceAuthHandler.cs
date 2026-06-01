using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.Tokens;

namespace SharedLibrary.Security.ServiceAuth;

/// <summary>
/// SEC.5 — Legacy manual-middleware implementation of the
/// <c>X-Bharat-ServiceToken</c> validator. Superseded by P1.6
/// <see cref="ServiceAuthSchemeHandler"/> which integrates with
/// the standard ASP.NET <c>AddAuthentication</c> /
/// <c>[Authorize]</c> / <c>FallbackPolicy</c> pipeline.
/// <para>This class is retained ONLY for the public
/// <see cref="SchemeName"/> constant referenced by the new scheme
/// handler. Production composition roots MUST call
/// <c>AddBharatServiceAuth(...)</c> instead of registering this as
/// middleware.</para>
/// </summary>
[Obsolete("P1.6: superseded by ServiceAuthSchemeHandler. Production composition roots must call AddBharatServiceAuth(...).", error: false)]
public sealed class ServiceAuthHandler
{
    public const string SchemeName = "BharatServiceJwt";

    private readonly RequestDelegate _next;
    private readonly ServiceAuthOptions _options;

    public ServiceAuthHandler(RequestDelegate next, ServiceAuthOptions options)
    {
        _next = next;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        // Health/metrics endpoints bypass auth.
        var path = ctx.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/health", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/metrics", StringComparison.OrdinalIgnoreCase))
        {
            await _next(ctx); return;
        }

        if (!ctx.Request.Headers.TryGetValue(BharatAuthHeaders.ServiceToken, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            // No token at all → leave anonymous and let MVC's [Authorize] reject if needed.
            await _next(ctx); return;
        }

        try
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
            var validationParams = new TokenValidationParameters
            {
                ValidIssuer = _options.Issuer,
                ValidAudience = _options.Audience,
                IssuerSigningKey = key,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(5),
            };
            var handler = new JwtSecurityTokenHandler();
            var principal = handler.ValidateToken(raw.ToString(), validationParams, out _);
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(principal.Claims, SchemeName,
                nameType: ClaimTypes.Name, roleType: ClaimTypes.Role));
        }
        catch
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsync("invalid service token");
            return;
        }

        await _next(ctx);
    }
}
