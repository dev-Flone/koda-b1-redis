using KodaStore.Application.DTOs;
using KodaStore.Domain.Entities;
using KodaStore.Application.Repositories;
using KodaStore.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace KodaStore.Application.Services;

public sealed class ProductService(IProductRepository repository, ICacheService cacheService, ILogger<ProductService> logger) : IProductService
{
    private readonly IProductRepository _repository = repository;
    private readonly ICacheService _cacheService = cacheService;
    private readonly ILogger<ProductService> _logger = logger;

    public async Task<bool> ActivateAsync(string productCode, CancellationToken cancellationToken = default)
    {
        return await _repository.ActivateAsync(productCode, cancellationToken);
    }

    // CREATE
    public async Task<ProductResponse?> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = new Product(request.CustomerId, request.ProductCode, request.Name, request.Price, request.Stock, request.Category);

        var created = await _repository.TryAddAsync(product, cancellationToken);

        return created ? ProductResponse.FromModel(product) : null;
    }

    public async Task<bool> DeactivateAsync(string productCode, CancellationToken cancellationToken = default)
    {
        return await _repository.DeactivateAsync(productCode, cancellationToken);
    }

    // DELETE
    public async Task<bool> DeleteAsync(string productCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productCode) || productCode.Trim().Length > 30)
        {
            return false;
        }

        var deleted = await _repository.TryDeleteAsync(productCode, cancellationToken);

        if (!deleted) return false;

        var normalizeCode = productCode.Trim().ToUpperInvariant();

        await _cacheService.RemoveAsync($"product: {normalizeCode}");

        return true;
    }

    public async Task<IEnumerable<Product>> GetActivateProductAsync(CancellationToken cancellationToken = default)
    {
        return await _repository.GetActivateProductAsync(cancellationToken);
    }

    // READ
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var cachedProducts = await _cacheService.GetOrCreateAsync<List<ProductResponse>>("products:all", async token =>
        {
            var products = await _repository.GetAllAsync(token);

            return [.. products.Select(ProductResponse.FromModel)];
        }, TimeSpan.FromMinutes(3));

        return cachedProducts ?? [];
    }

    // Get By Product Code with Redis
    public Task<ProductResponse?> GetByCodeAsync(string productCode, CancellationToken cancellationToken = default)
    {
        var normalizeCode = productCode.Trim().ToUpperInvariant();

        var cacheKey = $"product:{normalizeCode}";

        return _cacheService.GetOrCreateAsync<ProductResponse>(cacheKey,
        async token =>
        {
            var product = await _repository.GetByCodeAsync(normalizeCode, token);

            return product is null ? null : ProductResponse.FromModel(product);
        },
        TimeSpan.FromMinutes(2), cancellationToken);
    }

    // UPDATE
    public async Task<ProductResponse?> UpdateAsync(string productCode, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = new Product(request.CustomerId, productCode, request.Name, request.Price, request.Stock, request.Category);

        var updated = await _repository.TryUpdateAsync(product, cancellationToken);

        var normalizeCode = productCode.Trim().ToUpperInvariant();

        await _cacheService.RemoveAsync($"product: {normalizeCode}");

        return updated ? ProductResponse.FromModel(product) : null;
    }
}
