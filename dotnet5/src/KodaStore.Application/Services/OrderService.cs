using KodaStore.Application.Common;
using KodaStore.Application.DTOs;
using KodaStore.Application.Repositories;
using KodaStore.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace KodaStore.Application.Services;

public class OrderService(IOrderRepository repository, ILogger<OrderService> logger) : IOrderService
{
    private readonly IOrderRepository _repository = repository;
    private readonly ILogger<OrderService> _logger = logger;
    public async Task<Result<OrderDetailResponse>> ConfirmAsync(long id, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Confirm order {OrderId}", id);
        try
        {
            var order = await _repository.ConfirmAsync(id, cancellationToken);

            if (order is null)
            {
                _logger.LogInformation("Order {OrderId}", id);
                return Result<OrderDetailResponse>.Failure(ResultErrorType.NotFound, "Order tidak ditemukan");
            }
            _logger.LogInformation("Order {OrderId} confirmed successfully", id);
            return Result<OrderDetailResponse>.Success(order);
        }
        catch (OrderStateException e)
        {
            _logger.LogWarning("Confirmation rejected for order {OrderId}", id);
            return Result<OrderDetailResponse>.Failure(ResultErrorType.Conflict, e.Message);
        }
    }

    public Task<OrderDetailResponse> CreateAsync(CreateOrderRequest request, Guid userId, Guid idempotencyKey, CancellationToken cancellationToken)
    {
        if (request.Items is null || request.Items.Count == 0) throw new ArgumentException("Order minimal 1 item");

        if (request.Items.Any(i => string.IsNullOrWhiteSpace(i.ProductCode) || i.Quantity <= 0)) throw new ArgumentException("ProductCode dan Quantity harus valid.");

        var codes = request.Items.Select(i => i.ProductCode.Trim().ToUpperInvariant().ToArray());

        return _repository.CreateAsync(request, userId, idempotencyKey, cancellationToken);
    }

    public async Task<OrderDetailResponse?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Order {OrderId}", id);
        var order = await _repository.GetByIdAsync(id, cancellationToken);

        if (order is null)
        {
            _logger.LogInformation("Order {OrderId} was not found", id);
            return null;
        }

        _logger.LogInformation("Order {OrderId}, success {OrderStatus}", order.OrderId, order.Status);
        return order;
    }

    public Task<IReadOnlyList<OrderSummaryResponse>> GetPageAsync(int page, int size, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        size = Math.Clamp(size, 1, 50);

        if (page > 10000) throw new ArgumentException("Page terlalu besar untuk pagination");

        return _repository.GetPageAsync(page, size, cancellationToken);
    }
}
