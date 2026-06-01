// P1.6 — ServiceAuth scheme handler. Reason-trace Ns: cinema.prelaunch.auth.

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace SharedLibrary.Security.ServiceAuth;

/// <summary>
/// Real <see cref="AuthenticationHandler{TOptions}"/> implementation of the
/// <c>BharatServiceJwt</c> scheme. Replaces the legacy manual middleware
/// (<see cref="ServiceAuthHandler"/>) so the standard
/// <c>[Authorize(Roles=...)]</c> + <c>FallbackPolicy</c> pipeline works
/// end-to-end.
/// <para>Reason-trace Ns: <c>cinema.prelaunch.auth</c>.</para>
/// <para>Behavior:</para>
/// <list type="bullet">
///   <item>No <c>X-Bharat-ServiceToken</c> header -> <c>NoResult</c> (the
///         pipeline FallbackPolicy decides whether to challenge).</item>
///   <item>Header present but invalid (signature, issuer, audience,
///         lifetime) -> <c>Fail</c> with reason
///         <c>cinema.prelaunch.auth|invalid-token</c>.</item>
///   <item>Valid -> <c>Success</c> with a <see cref="ClaimsPrincipal"/>
///         carrying the standard role claim type so
///         <c>[Authorize(Roles=...)]</c> matches.</item>
/// </list>
/// </summary>
public sealed class ServiceAuthSchemeHandler : AuthenticationHandler<ServiceAuthSchemeOptions>
{
    public const string Ns = "cinema.prelaunch.auth";
    public const string SchemeName = ServiceAuthHandler.SchemeName;

    public ServiceAuthSchemeHandler(
        IOptionsMonitor<ServiceAuthSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(BharatAuthHeaders.ServiceToken, out var raw)
            || string.IsNullOrWhiteSpace(raw))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var token = raw.ToString();
        var opt = Options.Token;

        if (string.IsNullOrWhiteSpace(opt.SigningKey))
        {
            // No signing key configured: tokens cannot be validated. Fail
            // closed (Production won't reach here because
            // AddBharatServiceAuth throws on missing key; this guard exists
            // for in-memory tests that wire the scheme without a key).
            return Task.FromResult(AuthenticateResult.Fail(Ns + "|signing-key-missing"));
        }

        try
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opt.SigningKey));
            var validationParams = new TokenValidationParameters
            {
                ValidIssuer = opt.Issuer,
                ValidAudience = opt.Audience,
                IssuerSigningKey = key,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ValidateIssuer = true,
                ValidateAudience = true,
                RoleClaimType = ClaimTypes.Role,
                NameClaimType = ClaimTypes.Name,
                ClockSkew = TimeSpan.FromSeconds(5),
            };
            var handler = new JwtSecurityTokenHandler();
            var principal = handler.ValidateToken(token, validationParams, out _);

            // Re-wrap to make sure the role-claim type matches what
            // [Authorize(Roles=...)] looks for.
            var identity = new ClaimsIdentity(principal.Claims, SchemeName,
                nameType: ClaimTypes.Name, roleType: ClaimTypes.Role);
            var authPrincipal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(authPrincipal, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
        catch (Exception ex)
        {
            return Task.FromResult(AuthenticateResult.Fail(Ns + "|invalid-token: " + ex.GetType().Name));
        }
    }
}
