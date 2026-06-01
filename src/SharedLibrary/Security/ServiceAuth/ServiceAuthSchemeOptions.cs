// P1.6 — ServiceAuth scheme options. Reason-trace Ns: cinema.prelaunch.auth.

using Microsoft.AspNetCore.Authentication;

namespace SharedLibrary.Security.ServiceAuth;

/// <summary>
/// Scheme-options carrier consumed by <see cref="ServiceAuthSchemeHandler"/>.
/// Wraps the existing <see cref="ServiceAuthOptions"/> (signing key / issuer
/// / audience / lifetime) so the standard ASP.NET Core auth pipeline can
/// resolve them through <c>IOptionsMonitor&lt;TOptions&gt;</c>.
/// </summary>
public sealed class ServiceAuthSchemeOptions : AuthenticationSchemeOptions
{
    /// <summary>Bag of HMAC + token-shape settings.</summary>
    public ServiceAuthOptions Token { get; set; } = new();
}
