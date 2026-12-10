using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.DTOs.Orders;
using SmartSupport_AI.BLL.Services.Classes.Orders;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;
using SmartSupport_AI.DAL.Repositories.Interfaces.Orders;
using Xunit;
using static SmartSupport_AI.Tests.AIAgentListOrdersTests;

namespace SmartSupport_AI.Tests
{
    public class RefundOrderStatusTests
    {
        [Fact]
        public async Task Approving_a_refund_marks_the_order_as_refunded()
        {
            var order = DeliveredOrder();
            var service = CreateService(order, Refund(RefundStatuses.Pending), otherRefundedAmount: 0);

            await service.ChangeStatusAsync(new ChangeRefundStatusDto { RefundId = 1, NewStatus = RefundStatuses.Approved });

            Assert.Equal(OrderStatuses.Refunded, order.OrderStatus);
            Assert.Equal(OrderStatuses.Refunded, Assert.Single(order.TrackingEvents).Status);
        }

        [Fact]
        public async Task Rejecting_a_refund_leaves_the_order_delivered()
        {
            var order = DeliveredOrder();
            var service = CreateService(order, Refund(RefundStatuses.Pending), otherRefundedAmount: 0);

            await service.ChangeStatusAsync(new ChangeRefundStatusDto { RefundId = 1, NewStatus = RefundStatuses.Rejected });

            Assert.Equal(OrderStatuses.Delivered, order.OrderStatus);
            Assert.Empty(order.TrackingEvents);
        }

        [Fact]
        public async Task A_failed_refund_puts_the_order_back_to_delivered()
        {
            var order = DeliveredOrder();
            order.OrderStatus = OrderStatuses.Refunded;
            var service = CreateService(order, Refund(RefundStatuses.Approved), otherRefundedAmount: 0);

            await service.ChangeStatusAsync(new ChangeRefundStatusDto { RefundId = 1, NewStatus = RefundStatuses.Failed });

            Assert.Equal(OrderStatuses.Delivered, order.OrderStatus);
        }

        [Fact]
        public async Task A_failed_refund_keeps_the_order_refunded_when_another_refund_was_approved()
        {
            var order = DeliveredOrder();
            order.OrderStatus = OrderStatuses.Refunded;
            var service = CreateService(order, Refund(RefundStatuses.Approved), otherRefundedAmount: 50);

            await service.ChangeStatusAsync(new ChangeRefundStatusDto { RefundId = 1, NewStatus = RefundStatuses.Failed });

            Assert.Equal(OrderStatuses.Refunded, order.OrderStatus);
        }

        private static Order DeliveredOrder() => new()
        {
            OrderId = 5,
            OrderNumber = "BA-100005",
            OrderStatus = OrderStatuses.Delivered,
            TotalAmount = 300
        };

        private static RefundRequest Refund(string status) => new()
        {
            RefundId = 1,
            OrderId = 5,
            Amount = 100,
            Reason = "Broken",
            Status = status
        };

        // otherRefundedAmount: approved or completed refunds on the order besides this one.
        private static RefundService CreateService(Order order, RefundRequest refund, decimal otherRefundedAmount)
        {
            var refunds = Fake<IRefundRequestRepository>.Create(new()
            {
                ["GetByIdAsync"] = _ => Task.FromResult<RefundRequest?>(refund),
                [nameof(IRefundRequestRepository.GetTotalRefundedAmountAsync)] = _ =>
                    Task.FromResult(otherRefundedAmount + (refund.Status is RefundStatuses.Approved or RefundStatuses.Completed ? refund.Amount : 0))
            });

            var orders = Fake<IOrderRepository>.Create(new()
            {
                ["GetByIdAsync"] = _ => Task.FromResult<Order?>(order)
            });

            return new RefundService(
                refunds,
                Fake<IRefundStatusHistoryRepository>.Create(),
                orders,
                Fake<IConversationRepository>.Create());
        }
    }
}
