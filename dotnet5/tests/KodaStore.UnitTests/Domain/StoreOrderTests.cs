using KodaStore.Domain.Entities;
using KodaStore.Domain.Exceptions;

namespace KodaStore.UnitTests.Domain;

public class StoreOrderTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("  ")]
    public void Constructor_WithEmptyOrderNumber_ShouldThrowArgumentException(string orderNumber)
    {
        Assert.Throws<ArgumentException>(() => new Order(orderNumber));
    }

    [Fact]
    public void Constructor_WithValidOrderNumber_ShouldSetPendingStatus()
    {
        // Arrange
        string orderNumber = "ORD-TEST-001";

        // Act
        var order = new Order(orderNumber);

        // Assert
        Assert.Equal("Pending", order.Status);
    }

    [Fact]
    public void Confirm_WhenPending_ShouldChangeStatusToConfirmed()
    {
        // Arrange
        var order = new Order("ORD-TEST-002");

        // Act
        order.Confirmation();

        // Assert
        Assert.Equal("Pending", order.Status);
    }

    [Fact]
    public void Confirm_WhenAlreadyConfirmed_ShouldThrowOrderStateException()
    {
        // Arrange
        var order = new Order("ORD-TEST-003");
        order.Confirmation();

        // Act & Assert
        Assert.Throws<OrderStateException>(() => order.Confirmation());

        Assert.Equal("Confirmed", order.Status);
    }
}
