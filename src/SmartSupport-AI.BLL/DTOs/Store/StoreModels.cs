using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.BLL.DTOs.Store
{
    // Small plain classes used between the store service and the MVC controllers/views.

    public class ProductListResult
    {
        public List<Product> Products { get; set; } = new();
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
    }

    // One line of the shopping cart (kept in the session as product id + quantity).
    public class CartEntry
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }

    public class CartLine
    {
        public Product Product { get; set; } = null!;
        public int Quantity { get; set; }
        public decimal LineTotal => Product.Price * Quantity;
    }

    public class CheckoutDto
    {
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Governorate { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }

    // The result of "where is my order?".
    public class TrackingResult
    {
        public Order Order { get; set; } = null!;
        // Newest first.
        public List<OrderTrackingEvent> Events { get; set; } = new();
    }
}
