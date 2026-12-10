using FluentAssertions;
using Moq;
using OrderProcessing.Interfaces;
using OrderProcessing.Models;
using OrderProcessing.Services;

namespace LabWork7
{
    public class OrderServiceTests
    {
        private readonly Mock<IOrderRepository> _mockOrderRepo;
        private readonly Mock<ICustomerRepository> _mockCustomerRepo;
        private readonly Mock<IMessageBus> _mockMessageBus;
        private readonly OrderService _orderService;

        public OrderServiceTests()
        {
            _mockOrderRepo = new Mock<IOrderRepository>();
            _mockCustomerRepo = new Mock<ICustomerRepository>();
            _mockMessageBus = new Mock<IMessageBus>();

            _orderService = new OrderService(
                _mockOrderRepo.Object,
                _mockCustomerRepo.Object,
                _mockMessageBus.Object);
        }

        [Fact]
        public async Task CreateOrderAsync_WhenCustomerExists_ShouldCreateOrderAndPublishEvent()
        {
            var customerId = Guid.NewGuid();
            var customer = new Customer { Id = customerId, Name = "Игор", Email = "igor@test.ru" };
            var totalAmount = 1500.50m;

            _mockCustomerRepo.Setup(repo => repo.GetByIdAsync(customerId))
                .ReturnsAsync(customer);

            var result = await _orderService.CreateOrderAsync(customerId, totalAmount);

            result.Should().NotBeNull();
            result.CustomerId.Should().Be(customerId);
            result.TotalAmount.Should().Be(totalAmount);
            result.Status.Should().Be(OrderStatus.Pending);
            result.Id.Should().NotBeEmpty();
        }

        [Fact]
        public async Task CreateOrderAsync_WhenCustomerNotFound_ShouldThrowInvalidOperationException()
        {
            var customerId = Guid.NewGuid();

            _mockCustomerRepo.Setup(repo => repo.GetByIdAsync(customerId))
                .ReturnsAsync((Customer?)null);

            Func<Task> act = async () => await _orderService.CreateOrderAsync(customerId, 100m);
            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("Клиент не найден");
            _mockOrderRepo.Verify(repo => repo.AddAsync(It.IsAny<Order>()), Times.Never);
        }

        [Fact]
        public async Task ConformPaymentAsync_WhenOrderExists_ShouldUpdatesStatusAndPublishEvent()
        {
            var orderId = Guid.NewGuid();
            var order = new Order { Id = orderId, Status = OrderStatus.Pending };

            _mockOrderRepo.Setup(repo => repo.GetByIdAsync(orderId))
                .ReturnsAsync(order);

            await _orderService.ConfirmPaymentAsync(orderId);
            order.Status.Should().Be(OrderStatus.Paid);

            _mockOrderRepo.Verify(repo => repo.UpdateAsync(order), Times.Once);
            _mockMessageBus.Verify(bus => bus.PublishAsync("order.paid", It.IsAny<object>()), Times.Once);
        }

        [Fact]
        public async Task ConformPaymentAsync_WhenOrderNotFound_ShouldThrowInvalidOperationException()
        {
            var orderId = Guid.NewGuid();

            _mockOrderRepo.Setup(repo => repo.GetByIdAsync(orderId))
                .ReturnsAsync((Order?)null);

            Func<Task> act = async () => await _orderService.ConfirmPaymentAsync(orderId);

            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("Заказ не найден.");

            _mockOrderRepo.Verify(repo => repo.UpdateAsync(It.IsAny<Order>()), Times.Never);
        }

        [Fact]
        public async Task CancelOrderAsync_WhenOrderExists_ShouldUpdateStatusAndPublishEvent()
        {
            var orderId = Guid.NewGuid();
            var order = new Order { Id= orderId,Status=OrderStatus.Pending};

            _mockOrderRepo.Setup(repo => repo.GetByIdAsync(orderId))
                .ReturnsAsync(order);

            await _orderService.CancelOrderAsync(orderId);

            order.Status.Should().Be(OrderStatus.Cancelled);

            _mockOrderRepo.Verify(repo=>repo.UpdateAsync(order), Times.Once);
            _mockMessageBus.Verify(bus=>bus.PublishAsync("order.cancelled",It.IsAny<Order>()),Times.Once);
        }

        [Fact]
        public async Task CancelOrderAsync_WhenOrderNotFound_ShouldThrowInvalidException()
        {
            var orderId = Guid.NewGuid();

            _mockOrderRepo.Setup(repo => repo.GetByIdAsync(orderId))
                .ReturnsAsync((Order?)null);

            await _orderService.CancelOrderAsync(orderId);
            Func<Task> act = async () => await _orderService.CancelOrderAsync(orderId);

            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("Заказ не найден");
        }

        [Fact]
        public async Task ShipOrderAsync_WhenOrderIsPaid_ShouldUpdateStatusAndPublishEvent()
        {
            var orderId = Guid.NewGuid();
            var order = new Order { Id = orderId, Status = OrderStatus.Paid };

            _mockOrderRepo.Setup(repo => repo.GetByIdAsync(orderId))
                .ReturnsAsync(order);

            await _orderService.ShipOrderAsync(orderId);

            order.Status.Should().Be(OrderStatus.Shipped);

            _mockOrderRepo.Verify(repo => repo.UpdateAsync(order), Times.Once);
            _mockMessageBus.Verify(bus => bus.PublishAsync("order.shipped", It.IsAny<object>()), Times.Once);
        }

        [Fact]
        public async Task ShipOrderAsync_WhenOrderIsNotPaid_ShouldThrowInvalidException()
        {
            var orderId = Guid.NewGuid();
            var order = new Order { Id = orderId, Status = OrderStatus.Pending };

            _mockOrderRepo.Setup(repo => repo.GetByIdAsync(orderId))
                .ReturnsAsync(order);

            Func<Task> act = async () => await _orderService.ShipOrderAsync(orderId);

            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("Отправить можно тошлько оплаченный заказ");

            order.Status.Should().Be(OrderStatus.Pending);
            _mockOrderRepo.Verify(repo=>repo.UpdateAsync(It.IsAny<Order>()), Times.Never);
            _mockMessageBus.Verify(bus => bus.PublishAsync(It.IsAny<string>(), It.IsAny<object>()), Times.Never);
        }

        [Fact]
        public async Task ShipOrderAsync_WhenOrderNotFound_ShouldThrowInvalidException()
        {
            var orderId = Guid.NewGuid();
            
            _mockOrderRepo.Setup(repo => repo.GetByIdAsync(orderId))
                .ReturnsAsync((Order?)null);

            Func<Task> act = async () => await _orderService.ShipOrderAsync(orderId);

            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("Заказ не найден.");

            _mockOrderRepo.Verify(repo => repo.UpdateAsync(It.IsAny<Order>()), Times.Never);
            _mockMessageBus.Verify(bus => bus.PublishAsync(It.IsAny<string>(), It.IsAny<object>()), Times.Never);
        }
    }
}

