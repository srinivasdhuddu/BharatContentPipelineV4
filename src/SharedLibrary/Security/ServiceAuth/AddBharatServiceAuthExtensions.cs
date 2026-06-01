// P1.6 — DI surface for downstream services. Ns: cinema.prelaunch.auth.

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SharedLibrary.Security.ServiceAuth;

/// <summary>
/// One-call wiring for downstream microservices to participate in the
/// gateway-issued <c>X-Bharat-ServiceToken</c> auth scheme.
/// <para>Reason-trace Ns: <c>cinema.prelaunch.auth</c>.</para>
/// <para>Behavior:</para>
/// <list type="bullet">
///   <item>Registers the <c>BharatServiceJwt</c> authentication scheme
///         backed by <see cref="ServiceAuthSchemeHandler"/>.</item>
///   <item>Registers per-role <c>role:&lt;X&gt;</c> authorization policies
///         for every <see cref="BharatRoles.All"/> entry.</item>
///   <item>In <b>non-Development</b>: sets
///         <see cref="AuthorizationOptions.FallbackPolicy"/> to
///         <c>RequireAuthenticatedUser</c> so EVERY endpoint without an
///         explicit policy still demands auth (default-secure).</item>
///   <item>In <b>non-Development</b>: <c>BHARAT_SERVICEAUTH__SIGNING_KEY</c>
///         is REQUIRED; missing/blank throws
///         <c>InvalidOperationException("cinema.prelaunch.auth|prod|<key>-required")</c>.</item>
///   <item>In <b>Development</b>: no fallback policy and no required
///         config (mirrors P1.3 strict-prod / lenient-dev pattern; keeps
///         the existing 7798 test suite green).</item>
/// </list>
/// </summary>
public static class AddBharatServiceAuthExtensions
{
    public const string Ns = "cinema.prelaunch.auth";

    public static IServiceCollection AddBharatServiceAuth(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        // Env vars are exposed as BHARAT_SERVICEAUTH__SIGNING_KEY in docker
        // compose; the .NET env-var configuration provider rewrites `__`
        // segments to `:` before exposing them through IConfiguration. We
        // therefore read with the colon form (mirrors EnvKeyProvider in P1.5).
        var signingKey = configuration["BHARAT_SERVICEAUTH:SIGNING_KEY"]?.Trim() ?? string.Empty;
        var issuer     = configuration["BHARAT_SERVICEAUTH:ISSUER"]?.Trim();
        var audience   = configuration["BHARAT_SERVICEAUTH:AUDIENCE"]?.Trim();
        var lifetimeRaw = configuration["BHARAT_SERVICEAUTH:LIFETIME_SECONDS"];

        var isDev = environment.IsDevelopment();
        if (!isDev && string.IsNullOrWhiteSpace(signingKey))
        {
            throw new InvalidOperationException(Ns + "|prod|SIGNING_KEY-required");
        }

        var options = new ServiceAuthOptions
        {
            SigningKey      = signingKey,
            Issuer          = string.IsNullOrWhiteSpace(issuer)   ? "bharat.gateway"  : issuer!,
            Audience        = string.IsNullOrWhiteSpace(audience) ? "bharat.services" : audience!,
            LifetimeSeconds = int.TryParse(lifetimeRaw, out var s) && s > 0 ? s : 120,
        };

        services.AddSingleton(options);
        services.AddSingleton<ServiceTokenIssuer>();

        services.AddAuthentication(ServiceAuthSchemeHandler.SchemeName)
            .AddScheme<ServiceAuthSchemeOptions, ServiceAuthSchemeHandler>(
                ServiceAuthSchemeHandler.SchemeName,
                schemeOpt => schemeOpt.Token = options);

        services.AddAuthorization(authz =>
        {
            foreach (var role in BharatRoles.All)
            {
                authz.AddPolicy("role:" + role, p => p.RequireRole(role));
            }

            if (!isDev)
            {
                authz.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .AddAuthenticationSchemes(ServiceAuthSchemeHandler.SchemeName)
                    .RequireAuthenticatedUser()
                    .Build();
            }
        });

        return services;
    }
}
