using SmartSupport_AI.BLL.DTOs.Store;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.BLL.Services.Interfaces.Store
{
    public interface IStoreService
    {
        // Catalog
        Task<List<ProductCategory>> GetCategoriesAsync();
        Task<ProductListResult> SearchProductsAsync(string? categorySlug, string? search, string? sort, int page, int pageSize);
        Task<Product?> GetProductAsync(int productId);
        Task<List<Product>> GetFeaturedAsync(int count);
        Task<List<Product>> GetNewestAsync(int count);
        Task<List<Product>> GetRelatedAsync(Product product, int count);

        // Cart & checkout
        Task<List<CartLine>> GetCartLinesAsync(IEnumerable<CartEntry> entries);
        decimal GetShippingFee(string governorate, decimal subtotal);
        Task<Order> PlaceOrderAsync(int customerId, CheckoutDto dto, IEnumerable<CartEntry> entries);

        // Orders & tracking
        Task<List<Order>> GetCustomerOrdersAsync(int customerId);
        Task<TrackingResult?> GetCustomerOrderTrackingAsync(string orderNumber, int customerId);
        Task<TrackingResult?> TrackByPhoneAsync(string orderNumber, string phone);
        Task CancelOrderAsync(string orderNumber, int customerId);

        // Back office (administrator)
        Task<List<Order>> GetAllOrdersAsync(string? status);
        Task<TrackingResult?> GetOrderForAdminAsync(int orderId);
        Task UpdateOrderStatusAsync(int orderId, string newStatus, string? location);
        Task<List<Product>> GetAllProductsAsync();
        Task UpdateProductImageAsync(int productId, string imageUrl);
        Task UpdateProductAsync(int productId, decimal price, int stock, bool isActive, bool isFeatured);
    }
}
