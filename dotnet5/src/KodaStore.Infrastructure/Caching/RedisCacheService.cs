using System.Text.Json;
using KodaStore.Application.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace KodaStore.Infrastructure.Caching;

public class RedisCacheService(IDistributedCache cache, ILogger<RedisCacheService> logger) : ICacheService
{
    public async Task<T?> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T?>> factory, TimeSpan expiration, CancellationToken cancellationToken = default) where T : class
    {
        try
        {
            var cacheData = await cache.GetStringAsync(key, cancellationToken);

            if (cacheData is not null)
            {
                var result = JsonSerializer.Deserialize<T>(cacheData);

                if (result is not null)
                {
                    logger.LogDebug("Cache HIT for {cacheKey}", key);

                    return result;
                }
            }

            logger.LogDebug("Cache miss for {cacheKey}", key);
        }
        catch (Exception e) when (e is RedisConnectionException or RedisTimeoutException or JsonException)
        {
            logger.LogWarning(e, "cache read failed for {cacheKey}", key);
        }

        var data = await factory(cancellationToken);

        if (data is null) return null;

        try
        {
            var json = JsonSerializer.Serialize(data);

            await cache.SetStringAsync(key, json, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiration
            }, cancellationToken);
        }
        catch (Exception e) when (e is RedisConnectionException or RedisTimeoutException)
        {
            logger.LogWarning(e, "Cache write failed for {cacheKey}", key);
        }

        return data;
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await cache.RemoveAsync(key, cancellationToken);

            logger.LogDebug("Cache invalidation for {cache}", key);
        }
        catch (System.Exception)
        {

            throw;
        }
    }
}
