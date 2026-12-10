using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.DTOs.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.DAL.Contexts;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.BLL.Services.Classes.Store
{
    // All the shop logic in one place: catalog, cart totals, checkout, order tracking and the back office.
    // It talks to the DbContext directly to keep the code short and easy to follow.
    public class StoreService : IStoreService
    {
        public const string CashOnDelivery = "Cash on delivery";
        private const decimal FreeShippingFrom = 3000m;

        private readonly SmartSupportDbContext _db;

        public StoreService(SmartSupportDbContext db)
        {
            _db = db;
        }

        // ------------------------------------------------------------------ Catalog

        public Task<List<ProductCategory>> GetCategoriesAsync() =>
            _db.ProductCategories.AsNoTracking().OrderBy(c => c.ProductCategoryId).ToListAsync();

        public async Task<ProductListResult> SearchProductsAsync(string? categorySlug, string? search, string? sort, int page, int pageSize)
        {
            var query = _db.Products.AsNoTracking().Include(p => p.Category).Where(p => p.IsActive);

            if (!string.IsNullOrWhiteSpace(categorySlug))
                query = query.Where(p => p.Category.Slug == categorySlug);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var text = search.Trim();
                query = query.Where(p => p.Name.Contains(text) || p.Description.Contains(text) || p.Material.Contains(text));
            }

            query = sort switch
            {
                "price_asc" => query.OrderBy(p => p.Price),
                "price_desc" => query.OrderByDescending(p => p.Price),
                _ => query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.ProductId)
            };

            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Min(Math.Max(1, page), totalPages);

            var products = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            return new ProductListResult { Products = products, Page = page, TotalPages = totalPages, TotalCount = total };
        }

        public Task<Product?> GetProductAsync(int productId) =>
            _db.Products.AsNoTracking().Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.ProductId == productId && p.IsActive);

        public Task<List<Product>> GetFeaturedAsync(int count) =>
            _db.Products.AsNoTracking().Include(p => p.Category)
                .Where(p => p.IsActive && p.IsFeatured)
                .OrderBy(p => p.ProductId).Take(count).ToListAsync();

        public Task<List<Product>> GetNewestAsync(int count) =>
            _db.Products.AsNoTracking().Include(p => p.Category)
                .Where(p => p.IsActive)
                .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.ProductId).Take(count).ToListAsync();

        public Task<List<Product>> GetRelatedAsync(Product product, int count) =>
            _db.Products.AsNoTracking().Include(p => p.Category)
                .Where(p => p.IsActive && p.ProductCategoryId == product.ProductCategoryId && p.ProductId != product.ProductId)
                .OrderBy(p => p.ProductId).Take(count).ToListAsync();

        // ------------------------------------------------------------------ Cart & checkout

        public async Task<List<CartLine>> GetCartLinesAsync(IEnumerable<CartEntry> entries)
        {
            var wanted = entries.Where(e => e.Quantity > 0).ToList();
            var ids = wanted.Select(e => e.ProductId).ToList();

            var products = await _db.Products.AsNoTracking()
                .Where(p => ids.Contains(p.ProductId) && p.IsActive)
                .ToDictionaryAsync(p => p.ProductId);

            return wanted
                .Where(e => products.ContainsKey(e.ProductId))
                .Select(e => new CartLine { Product = products[e.ProductId], Quantity = e.Quantity })
                .ToList();
        }

        // Delivery fee by region (governorate names are Arabic, as in the checkout list). Orders of 3000 EGP or more ship free.
        public decimal GetShippingFee(string governorate, decimal subtotal)
        {
            if (subtotal >= FreeShippingFrom) return 0m;

            return governorate switch
            {
                "القاهرة" or "الجيزة" => 40m,
                "الإسكندرية" => 55m,
                _ => 70m
            };
        }

        public async Task<Order> PlaceOrderAsync(int customerId, CheckoutDto dto, IEnumerable<CartEntry> entries)
        {
            var entryList = entries.Where(e => e.Quantity > 0).ToList();
            if (entryList.Count == 0)
                throw new InvalidOperationException("Your cart is empty.");

            // Tracked products, so the stock can be reduced in the same save.
            var ids = entryList.Select(e => e.ProductId).ToList();
            var products = await _db.Products.Where(p => ids.Contains(p.ProductId) && p.IsActive)
                .ToDictionaryAsync(p => p.ProductId);

            var items = new List<OrderItem>();
            foreach (var entry in entryList)
            {
                if (!products.TryGetValue(entry.ProductId, out var product))
                    throw new InvalidOperationException("One of the items in your cart is no longer available.");

                if (entry.Quantity > product.Stock)
                    throw new InvalidOperationException(
                        product.Stock == 0
                            ? $"\"{product.Name}\" is out of stock."
                            : $"Only {product.Stock} piece(s) of \"{product.Name}\" are left.");

                product.Stock -= entry.Quantity;
                items.Add(new OrderItem
                {
                    ProductId = product.ProductId,
                    ProductName = product.Name,
                    UnitPrice = product.Price,
                    Quantity = entry.Quantity
                });
            }

            var subtotal = items.Sum(i => i.UnitPrice * i.Quantity);
            var fee = GetShippingFee(dto.Governorate, subtotal);
            var now = DateTime.UtcNow;

            var order = new Order
            {
                CustomerId = customerId,
                OrderNumber = await NextOrderNumberAsync(),
                OrderStatus = OrderStatuses.Pending,
                TotalAmount = subtotal + fee,
                ShippingFee = fee,
                PlacedAt = now,
                ShippingName = dto.FullName.Trim(),
                ShippingPhone = dto.Phone.Trim(),
                Governorate = dto.Governorate,
                City = dto.City.Trim(),
                ShippingAddress = dto.Address.Trim(),
                PaymentMethod = CashOnDelivery,
                EstimatedDelivery = now.AddDays(EstimatedDays(dto.Governorate)),
                Items = items
            };

            order.TrackingEvents.Add(BuildTrackingEvent(order, OrderStatuses.Pending, now, null));

            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            await NotifyCustomerAsync(customerId, BuildPlacedMessage(order, subtotal));
            return order;
        }

        // ------------------------------------------------------------------ Orders & tracking

        public Task<List<Order>> GetCustomerOrdersAsync(int customerId) =>
            _db.Orders.AsNoTracking().Include(o => o.Items)
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.PlacedAt).ToListAsync();

        public async Task<TrackingResult?> GetCustomerOrderTrackingAsync(string orderNumber, int customerId)
        {
            var order = await _db.Orders.AsNoTracking()
                .Include(o => o.Items).Include(o => o.TrackingEvents)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber.Trim() && o.CustomerId == customerId);
            return ToResult(order);
        }

        // Guests can track with the order number + the phone number used at checkout.
        public async Task<TrackingResult?> TrackByPhoneAsync(string orderNumber, string phone)
        {
            var order = await _db.Orders.AsNoTracking()
                .Include(o => o.Items).Include(o => o.TrackingEvents)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber.Trim() && o.ShippingPhone == phone.Trim());
            return ToResult(order);
        }

        public async Task CancelOrderAsync(string orderNumber, int customerId)
        {
            var order = await _db.Orders.Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber.Trim() && o.CustomerId == customerId)
                ?? throw new KeyNotFoundException("Order not found.");

            if (order.OrderStatus != OrderStatuses.Pending && order.OrderStatus != OrderStatuses.Processing)
                throw new InvalidOperationException("This order has already been shipped, so it can no longer be cancelled.");

            await ChangeStatusAsync(order, OrderStatuses.Cancelled, null);
            await _db.SaveChangesAsync();
            await NotifyStatusAsync(order);
        }

        // ------------------------------------------------------------------ Back office

        public Task<List<Order>> GetAllOrdersAsync(string? status)
        {
            var query = _db.Orders.AsNoTracking().Include(o => o.Items).AsQueryable();
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(o => o.OrderStatus == status);
            return query.OrderByDescending(o => o.PlacedAt).Take(200).ToListAsync();
        }

        public async Task<TrackingResult?> GetOrderForAdminAsync(int orderId)
        {
            var order = await _db.Orders.AsNoTracking()
                .Include(o => o.Items).Include(o => o.TrackingEvents).Include(o => o.Customer).ThenInclude(c => c.User)
                .FirstOrDefaultAsync(o => o.OrderId == orderId);
            return ToResult(order);
        }

        public async Task UpdateOrderStatusAsync(int orderId, string newStatus, string? location)
        {
            var order = await _db.Orders.Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderId == orderId)
                ?? throw new KeyNotFoundException("Order not found.");

            if (!AllStatuses.Contains(newStatus))
                throw new ArgumentException("Unknown status.");

            if (order.OrderStatus == OrderStatuses.Delivered || order.OrderStatus == OrderStatuses.Cancelled)
                throw new InvalidOperationException($"A {order.OrderStatus.ToLower()} order can no longer be changed.");

            await ChangeStatusAsync(order, newStatus, location);
            await _db.SaveChangesAsync();
            await NotifyStatusAsync(order);
        }

        public Task<List<Product>> GetAllProductsAsync() =>
            _db.Products.AsNoTracking().Include(p => p.Category).OrderBy(p => p.ProductId).ToListAsync();

        public async Task UpdateProductImageAsync(int productId, string imageUrl)
        {
            var product = await _db.Products.FindAsync(productId)
                ?? throw new KeyNotFoundException("Product not found.");

            product.ImageUrl = imageUrl;
            await _db.SaveChangesAsync();
        }

        public async Task UpdateProductAsync(int productId, decimal price, int stock, bool isActive, bool isFeatured)
        {
            if (price <= 0) throw new ArgumentException("Price must be greater than zero.");
            if (stock < 0) throw new ArgumentException("Stock cannot be negative.");

            var product = await _db.Products.FindAsync(productId)
                ?? throw new KeyNotFoundException("Product not found.");

            product.Price = price;
            product.Stock = stock;
            product.IsActive = isActive;
            product.IsFeatured = isFeatured;
            await _db.SaveChangesAsync();
        }


        // ------------------------------------------------------------------ Direct message from the assistant

        private static string Money(decimal value) =>
            value.ToString("#,0.##", CultureInfo.InvariantCulture) + " EGP";

        private static string BuildPlacedMessage(Order order, decimal subtotal)
        {
            var lines = string.Join("\n", order.Items.Select(i =>
                $"- {i.Quantity} x {i.ProductName} ({Money(i.UnitPrice * i.Quantity)})"));
            var shipping = order.ShippingFee == 0 ? "Free" : Money(order.ShippingFee);
            var eta = order.EstimatedDelivery.HasValue
                ? order.EstimatedDelivery.Value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
                : "soon";

            return $"Thank you, {order.ShippingName}! Your order {order.OrderNumber} has been received.\n\n" +
                   $"{lines}\n\n" +
                   $"Items: {Money(subtotal)}\n" +
                   $"Shipping to {order.Governorate}: {shipping}\n" +
                   $"Total to pay on delivery: {Money(order.TotalAmount)}\n\n" +
                   $"Estimated delivery: {eta}. I will message you here whenever the order moves, " +
                   "and you can follow it any time from My orders.";
        }

        private async Task NotifyStatusAsync(Order order)
        {
            var location = await _db.OrderTrackingEvents
                .Where(e => e.OrderId == order.OrderId)
                .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.OrderTrackingEventId)
                .Select(e => e.Location)
                .FirstOrDefaultAsync();

            await NotifyCustomerAsync(order.CustomerId, BuildStatusMessage(order, location));
        }

        private static string BuildStatusMessage(Order order, string? location)
        {
            var where = string.IsNullOrWhiteSpace(location) ? string.Empty : $" ({location})";

            return order.OrderStatus switch
            {
                OrderStatuses.Processing => $"Good news! Order {order.OrderNumber} is being prepared and packed{where}.",
                OrderStatuses.Shipped => $"Order {order.OrderNumber} has left our workshop and is on its way{where}.",
                OrderStatuses.OutForDelivery => $"Order {order.OrderNumber} is out for delivery today{where}. " +
                                                $"Please keep {Money(order.TotalAmount)} ready for the courier.",
                OrderStatuses.Delivered => $"Order {order.OrderNumber} was delivered. We hope you love it! " +
                                           "If anything is wrong, just tell me here.",
                OrderStatuses.Cancelled => $"Order {order.OrderNumber} was cancelled and the items went back to stock.",
                _ => $"Order {order.OrderNumber} is now \"{order.OrderStatus}\"{where}."
            };
        }

        // Posts the text as an assistant message in the customer's open chat (starts one if needed),
        // so the customer sees it in the chat bubble. It never makes the order itself fail.
        private async Task NotifyCustomerAsync(int customerId, string text)
        {
            try
            {
                var chat = await _db.Conversations
                    .Where(c => c.CustomerId == customerId && c.Status == "Active")
                    .OrderByDescending(c => c.StartedAt)
                    .FirstOrDefaultAsync();

                if (chat == null)
                {
                    var config = await _db.AIConfigurations.Where(a => a.IsActive).OrderByDescending(a => a.ConfigId).FirstOrDefaultAsync();
                    if (config == null) return;

                    chat = new Conversation
                    {
                        CustomerId = customerId,
                        ConfigId = config.ConfigId,
                        Status = "Active",
                        StartedAt = DateTime.UtcNow
                    };
                    _db.Conversations.Add(chat);
                    await _db.SaveChangesAsync();
                }

                var last = await _db.Messages.Where(m => m.ConversationId == chat.ConversationId)
                    .MaxAsync(m => (int?)m.SequenceNo) ?? 0;

                _db.Messages.Add(new Message
                {
                    ConversationId = chat.ConversationId,
                    SequenceNo = last + 1,
                    SenderType = "AI",
                    Content = text,
                    SentAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
            }
            catch (Exception)
            {
                // The order is already saved; a missing chat message must never break the checkout.
            }
        }

        // ------------------------------------------------------------------ Helpers

        public static readonly string[] AllStatuses =
        {
            OrderStatuses.Pending, OrderStatuses.Processing, OrderStatuses.Shipped,
            OrderStatuses.OutForDelivery, OrderStatuses.Delivered, OrderStatuses.Cancelled
        };

        private async Task ChangeStatusAsync(Order order, string newStatus, string? location)
        {
            order.OrderStatus = newStatus;

            // A cancelled order puts its pieces back on the shelf.
            if (newStatus == OrderStatuses.Cancelled)
            {
                foreach (var item in order.Items)
                {
                    var product = await _db.Products.FindAsync(item.ProductId);
                    if (product != null) product.Stock += item.Quantity;
                }
            }

            _db.OrderTrackingEvents.Add(BuildTrackingEvent(order, newStatus, DateTime.UtcNow, location));
        }

        // Also used by the demo-data seeder.
        public static OrderTrackingEvent BuildTrackingEvent(Order order, string status, DateTime when, string? location)
        {
            var (title, defaultLocation) = status switch
            {
                OrderStatuses.Pending => ("Order placed - waiting for confirmation", "بيت العتيق أونلاين"),
                OrderStatuses.Processing => ("Order confirmed - our craftsmen are packing it", "ورشة بيت العتيق - المقطم، القاهرة"),
                OrderStatuses.Shipped => ("Shipped - handed to the courier", "مركز الفرز - القاهرة"),
                OrderStatuses.OutForDelivery => ("Out for delivery - the courier is on the way to you", order.City),
                OrderStatuses.Delivered => ("Delivered - enjoy your piece!", order.City),
                _ => ("Order cancelled", "بيت العتيق أونلاين")
            };

            return new OrderTrackingEvent
            {
                Order = order,
                Status = status,
                Title = title,
                Location = string.IsNullOrWhiteSpace(location) ? defaultLocation : location.Trim(),
                CreatedAt = when
            };
        }

        private async Task<string> NextOrderNumberAsync()
        {
            // BA-100001, BA-100002, ... (the older support-demo orders are called SS-xxxx).
            var count = await _db.Orders.CountAsync(o => o.OrderNumber.StartsWith("BA-"));
            var number = 100001 + count;
            while (await _db.Orders.AnyAsync(o => o.OrderNumber == "BA-" + number)) number++;
            return "BA-" + number;
        }

        private static int EstimatedDays(string governorate) => governorate switch
        {
            "القاهرة" or "الجيزة" => 2,
            "الإسكندرية" => 3,
            _ => 5
        };

        private static TrackingResult? ToResult(Order? order) =>
            order == null
                ? null
                : new TrackingResult { Order = order, Events = order.TrackingEvents.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.OrderTrackingEventId).ToList() };
    }
}
