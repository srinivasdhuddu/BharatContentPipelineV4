using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace SharedLibrary.Security.ServiceAuth;

/// <summary>
/// SEC.5 — Issues short-lived (≤120 s) HS256 JWTs that the API Gateway stamps
/// onto every proxied request as the <c>X-Bharat-ServiceToken</c> header.
/// Downstream services validate via <see cref="ServiceTokenValidator"/>.
/// </summary>
public sealed class ServiceTokenIssuer
{
    private readonly ServiceAuthOptions _options;
    public ServiceTokenIssuer(ServiceAuthOptions options) => _options = options;

    public string Issue(
        string callerService,
        string user,
        IReadOnlyCollection<string> roles,
        string? tenantId = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("svc", callerService),
        };
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            // P1.6 — propagate tenant for downstream per-tenant quotas.
            claims.Add(new Claim("tid", tenantId));
        }
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var token = new JwtSecurityToken(
            issuer:   _options.Issuer,
            audience: _options.Audience,
            claims:   claims,
            notBefore: DateTime.UtcNow.AddSeconds(-5),
            expires:   DateTime.UtcNow.AddSeconds(_options.LifetimeSeconds),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class ServiceAuthOptions
{
    public string SigningKey      { get; init; } = string.Empty;
    public string Issuer          { get; init; } = "bharat.gateway";
    public string Audience        { get; init; } = "bharat.services";
    public int    LifetimeSeconds { get; init; } = 120;
}
