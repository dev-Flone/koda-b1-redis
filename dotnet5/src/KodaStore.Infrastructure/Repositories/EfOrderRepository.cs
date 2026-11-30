using KodaStore.Application.Repositories;
using KodaStore.Infrastructure.Data;
using KodaStore.Application.DTOs;
using KodaStore.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using KodaStore.Infrastructure.Data.Entities;
using KodaStore.Application.Common;
using System.Text.Json;
using System.Text;
using System.Security.Cryptography;

namespace KodaStore.Infrastructure.Repositories;

public sealed class EfOrderRepository(AppDbContext db, ILogger<EfOrderRepository> logger) : IOrderRepository
{
    private readonly AppDbContext _db = db;
    private readonly ILogger<EfOrderRepository> _logger = logger;

    public async Task<OrderDetailResponse?> ConfirmAsync(long id, CancellationToken cancellationToken)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == id, cancellationToken);
        if (order is null) return null;

        order.Confirmation();
        await _db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task<OrderDetailResponse> CreateAsync(CreateOrderRequest request, Guid userId, Guid idempotencyKey, CancellationToken cancellationToken)
    {
        var requestHash = ComputeRequestHash(request);

        var existing = await FindRequestAsync(userId, idempotencyKey, cancellationToken);

        if (existing is not null) return ReplayResponse(existing, requestHash);

        try
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

            OrderDetailResponse response;

            try
            {
                var idempotencyRequest = new OrderIdempotencyRequest(userId, idempotencyKey, requestHash);

                _db.OrderIdempotencyRequests.Add(idempotencyRequest);

                await _db.SaveChangesAsync(cancellationToken);

                response = await CreateOrderCoreAsync(request, cancellationToken);

                idempotencyRequest.Complete(JsonSerializer.Serialize(response));

                await _db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);

                throw;
            }
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("New order {OrderId} committed successfully", response.OrderId);

            return response;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            _db.ChangeTracker.Clear();

            var savedRequest = await FindRequestAsync(userId, idempotencyKey, cancellationToken);

            if (savedRequest is not null) return ReplayResponse(savedRequest, requestHash);

            var orderNumber = request.OrderNumber
                                .Trim()
                                .ToUpperInvariant();

            if (await _db.Orders.AnyAsync(o => o.OrderNumber == orderNumber, cancellationToken)) throw new OrderConflictException("OrderNumber sudah digunakan");

            throw;
        }
    }

    public async Task<OrderDetailResponse?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Querying order detail for {OrderId}", id);

        var order = await _db.Orders.AsNoTracking().Include(o => o.Items).ThenInclude(i => i.Product).FirstOrDefaultAsync(o => o.OrderId == id, cancellationToken);

        return order is null ? null : MapDetail(order);
    }

    public async Task<IReadOnlyList<OrderSummaryResponse>> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = _db.Orders.AsNoTracking().OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.OrderId).Skip((page - 1) * pageSize).Take(pageSize).Select(o => new OrderSummaryResponse(
            o.OrderId, o.OrderNumber, o.OrderDate, o.Status, o.Items.Sum(i => i.Quantity * i.UnitPrice)
        ));

        string sqlQuery = query.ToQueryString();
        Console.WriteLine(sqlQuery);

        return await query.ToListAsync(cancellationToken);
    }

    public static OrderDetailResponse MapDetail(Order order)
    {
        var items = order.Items
       .OrderBy(i => i.OrderItemId)
       .Select(i => new OrderItemResponse(
           i.ProductCode, i.Product.Name, i.Quantity, i.UnitPrice, i.Quantity * i.UnitPrice
       )).ToArray();

        return new OrderDetailResponse(order.OrderId, order.OrderNumber, order.OrderDate, order.Status, items.Sum(i => i.Subtotal), items);
    }


    // Helper
    private static string ComputeRequestHash(CreateOrderRequest request)
    {
        var normalizeRequest = new
        {
            OrderNumber = request.OrderNumber
                                    .Trim()
                                    .ToUpperInvariant(),
            Items = request.Items.Select(i => new
            {
                ProductCode = i.ProductCode
                                .Trim()
                                .ToUpperInvariant(),
                i.Quantity
            }).ToArray()
        };

        var json = JsonSerializer.Serialize(normalizeRequest);

        var bytes = Encoding.UTF8.GetBytes(json);

        var hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }
    private Task<OrderIdempotencyRequest?> FindRequestAsync(Guid userId, Guid key, CancellationToken cancellationToken)
    {
        return _db.OrderIdempotencyRequests
                .AsNoTracking()
                .SingleOrDefaultAsync(x => x.UserId == userId && x.Key == key, cancellationToken);
    }

    private OrderDetailResponse ReplayResponse(OrderIdempotencyRequest savedRequest, string requestHash)
    {
        if (savedRequest.RequestHash != requestHash) throw new OrderConflictException("Idempotency key sudah digunakan untuk payload yang berbeda.");

        if (savedRequest.Status != "Completed" || savedRequest.ResponseJson is null) throw new OrderConflictException("Request belum selesai diproses");

        var response = JsonSerializer.Deserialize<OrderDetailResponse>(savedRequest.ResponseJson) ?? throw new InvalidOperationException("Store order response tidak valid");

        _logger.LogInformation("Yang sudah tersedia {OrderId}", response.OrderId);

        return response;
    }

    private async Task<OrderDetailResponse> CreateOrderCoreAsync(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var orderNumber = request.OrderNumber.Trim().ToUpperInvariant();

        if (await _db.Orders.AnyAsync(o => o.OrderNumber == orderNumber, cancellationToken)) throw new OrderConflictException("OrderNumber sudah digunakan");

        var items = request.Items
                    .Select(i => new
                    {
                        Code = i.ProductCode.Trim().ToUpperInvariant(),
                        i.Quantity
                    })
                    .OrderBy(i => i.Code)
                    .ThenBy(i => i.Quantity)
                    .ToArray();

        var codes = items.Select(i => i.Code).Distinct().ToArray();

        var products = await _db.Products.Where(p => codes.Contains(p.ProductCode)).ToDictionaryAsync(p => p.ProductCode, cancellationToken);

        var order = new Order(orderNumber);

        foreach (var item in items)
        {
            if (!products.TryGetValue(item.Code, out var product)) throw new ArgumentException($"Product Code {item.Code} tidak ditemukan");

            order.AddItem(product, item.Quantity);
        }

        _db.Orders.Add(order);

        await _db.SaveChangesAsync(cancellationToken);

        return (await GetByIdAsync(order.OrderId, cancellationToken))!;
    }
}

