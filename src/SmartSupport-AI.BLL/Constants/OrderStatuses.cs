namespace SmartSupport_AI.BLL.Constants
{
    public static class OrderStatuses
    {
        public const string Pending = "Pending";
        public const string Processing = "Processing";
        public const string Shipped = "Shipped";
        public const string OutForDelivery = "Out for Delivery";
        public const string Delivered = "Delivered";
        public const string Cancelled = "Cancelled";
        // Set automatically when an admin approves a refund for the order; never chosen by hand.
        public const string Refunded = "Refunded";
    }
}
