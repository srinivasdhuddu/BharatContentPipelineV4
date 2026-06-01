using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SharedLibrary.Caching;

/// <summary>
/// PERF.3 — DI wiring for the cache abstraction.  Services call
/// <c>services.AddBharatCaching(config)</c> in <c>Program.cs</c> (deferred to DEPLOY.x).
///
/// Selection rule:
///   • <c>BHARAT_REDIS__CONNECTION</c> set → registers <see cref="RedisCache"/>
///     (in-memory-fallback enabled until DEPLOY.x flips it off).
///   • else                              → registers <see cref="InMemoryCache"/>.
/// </summary>
public static class CachingExtensions
{
    public static IServiceCollection AddBharatCaching(this IServiceCollection services, IConfiguration config)
    {
        var redisConn = config["BHARAT_REDIS__CONNECTION"];
        if (!string.IsNullOrWhiteSpace(redisConn))
            services.AddSingleton<ICache>(_ => new RedisCache(redisConn, useInMemoryFallback: true));
        else
            services.AddSingleton<ICache, InMemoryCache>();
        return services;
    }
}
