using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.Services.Classes.Store;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.PL.Infrastructure;
using Xunit;

namespace SmartSupport_AI.Tests
{
    public class StoreTests
    {
        // The shipping fee does not touch the database, so the service can be created without one.
        private readonly StoreService _store = new(null!);

        [Theory]
        [InlineData("القاهرة", 1000, 40)]
        [InlineData("الجيزة", 1000, 40)]
        [InlineData("الإسكندرية", 1000, 55)]
        [InlineData("أسوان", 1000, 70)]
        [InlineData("أسوان", 3000, 0)]
        [InlineData("القاهرة", 5000, 0)]
        public void Shipping_fee_depends_on_governorate_and_is_free_from_3000(string governorate, decimal subtotal, decimal expected)
        {
            Assert.Equal(expected, _store.GetShippingFee(governorate, subtotal));
        }

        [Theory]
        [InlineData("Pending", 0)]
        [InlineData("Processing", 1)]
        [InlineData("Shipped", 2)]
        [InlineData("Out for Delivery", 3)]
        [InlineData("Delivered", 4)]
        [InlineData("Cancelled", -1)]
        public void Tracking_step_index_follows_the_journey(string status, int expected)
        {
            Assert.Equal(expected, StoreFormat.StepIndex(status));
        }

        [Fact]
        public void New_orders_start_with_an_order_placed_event()
        {
            var order = new Order { City = "طنطا" };
            var ev = StoreService.BuildTrackingEvent(order, OrderStatuses.Pending, DateTime.UtcNow, null);

            Assert.Equal(OrderStatuses.Pending, ev.Status);
            Assert.Same(order, ev.Order);
        }

        [Fact]
        public void Out_for_delivery_event_uses_the_customers_city_by_default()
        {
            var order = new Order { City = "طنطا" };
            var ev = StoreService.BuildTrackingEvent(order, OrderStatuses.OutForDelivery, DateTime.UtcNow, null);

            Assert.Equal("طنطا", ev.Location);
        }

        [Fact]
        public void Money_is_shown_in_egyptian_pounds()
        {
            Assert.Equal("EGP 1,450", StoreFormat.Money(1450m));
            Assert.Equal("EGP 99.50", StoreFormat.Money(99.5m));
        }
    }
}
