using KodaStore.Application.DTOs;
using KodaStore.Application.Repositories;
using KodaStore.Application.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace KodaStore.UnitTests.Application;

public class OrderServiceTests
{
    private readonly Mock<IOrderRepository> _repository;
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _repository = new Mock<IOrderRepository>();
        _service = new OrderService(
            _repository.Object,
            NullLogger<OrderService>.Instance
        );
    }

    [Fact]
    public async Task GetByIdAsync_WhenOrderNotFound_ShouldReturnNull()
    {
        // Arrange
        long orderId = 999;

        _repository.Setup(repository => repository.GetByIdAsync(orderId, It.IsAny<CancellationToken>())).ReturnsAsync((OrderDetailResponse?)null);

        // Act
        var result = await _service.GetByIdAsync(orderId, CancellationToken.None);

        // Assert
        Assert.Null(result);

        _repository.Verify(repository => repository.GetByIdAsync(orderId, It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task GetByIdAsync_WhenOrderExists_ShouldReturnOrder()
    {
        // Arrange
        long orderId = 1;

        var expected = new OrderDetailResponse(orderId, "ORD-TEST-001", new DateTimeOffset(2026, 11, 27, 0, 0, 0, TimeSpan.Zero), "Pending", 100_000m,
        [
            new OrderItemResponse(
                "PR-001",
                "Keyboard",
                1,
                100_000m,
                100_000m
            )
        ]);
        _repository.Setup(repository => repository.GetByIdAsync(orderId, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        // Act
        var result = await _service.GetByIdAsync(orderId, CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(expected.OrderId, result.OrderId);
        Assert.Equal(expected.Status, result.Status);

        _repository.Verify(repository => repository.GetByIdAsync(orderId, It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task GetTaskAsync_WhenRepositoryFails_ShouldPropagateException()
    {
        // Arrage
        _repository.Setup(repository => repository.GetByIdAsync(1, It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("Simulated database timeout"));

        // Act & Assert
        await Assert.ThrowsAsync<TimeoutException>(() => _service.GetByIdAsync(1, CancellationToken.None));
    }
}
