namespace KodaStore.Application.Abstractions;

public interface ICacheService
{
    Task<T?> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T?>> factory,
        TimeSpan expiration,
        CancellationToken cancellationTokenFactory = default
    ) where T : class;

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}
