using System;

namespace SmartSupport_AI.DAL.Entites
{
    public class Order
    {
        public int OrderId { get; set; }

        public int CustomerId { get; set; }

        public string OrderNumber { get; set; } = string.Empty;

        public string OrderStatus { get; set; } = string.Empty;

        public decimal TotalAmount { get; set; }

        public DateTime PlacedAt { get; set; }

        // Delivery details copied from the checkout form (empty for orders created before the store existed).
        public string ShippingName { get; set; } = string.Empty;

        public string ShippingPhone { get; set; } = string.Empty;

        public string Governorate { get; set; } = string.Empty;

        public string City { get; set; } = string.Empty;

        public string ShippingAddress { get; set; } = string.Empty;

        public string PaymentMethod { get; set; } = string.Empty;

        public decimal ShippingFee { get; set; }

        public DateTime? EstimatedDelivery { get; set; }

        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

        public ICollection<OrderTrackingEvent> TrackingEvents { get; set; } = new List<OrderTrackingEvent>();

        public Customer Customer { get; set; } = null!;

        public ICollection<OrderStatusCheck> StatusChecks { get; set; } = new List<OrderStatusCheck>();

        public ICollection<RefundRequest> RefundRequests { get; set; } = new List<RefundRequest>();
    }
}
