namespace SmartSupport_AI.DAL.Entites
{
    // One step in the journey of an order: "Order placed", "Left Cairo hub", "Out for delivery"...
    // The tracking page shows all events of an order, newest first.
    public class OrderTrackingEvent
    {
        public int OrderTrackingEventId { get; set; }

        public int OrderId { get; set; }

        // One of BLL.Constants.OrderStatuses at the time of the event.
        public string Status { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Location { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public Order Order { get; set; } = null!;
    }
}
