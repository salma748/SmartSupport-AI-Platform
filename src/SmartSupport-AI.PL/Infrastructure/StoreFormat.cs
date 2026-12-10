using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using SmartSupport_AI.BLL.Constants;

namespace SmartSupport_AI.PL.Infrastructure
{
    // Small helpers used by the Razor views (money, dates, status colours, tracking steps).
    public static class StoreFormat
    {
        // First picture that exists in wwwroot/img/products, real photos (jpg/png/webp) before the drawn .svg.
        // Example: Photo(env, "lamps-cover", "lamps-1")
        public static string Photo(IWebHostEnvironment env, params string[] baseNames)
        {
            var folder = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "img", "products");
            foreach (var name in baseNames)
                foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp", ".svg" })
                    if (File.Exists(Path.Combine(folder, name + ext)))
                        return $"/img/products/{name}{ext}";
            return $"/img/products/{baseNames[^1]}.svg";
        }

        public static string Money(decimal amount) =>
            "EGP " + amount.ToString(amount % 1 == 0 ? "N0" : "N2", CultureInfo.InvariantCulture);

        // Dates are stored in UTC; show them in Egypt time.
        public static DateTime Local(DateTime utc)
        {
            var value = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
            foreach (var id in new[] { "Africa/Cairo", "Egypt Standard Time" })
            {
                try { return TimeZoneInfo.ConvertTimeFromUtc(value, TimeZoneInfo.FindSystemTimeZoneById(id)); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            return value.ToLocalTime();
        }

        public static string Date(DateTime utc) => Local(utc).ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

        public static string DateTimeText(DateTime utc) => Local(utc).ToString("dd MMM yyyy, hh:mm tt", CultureInfo.InvariantCulture);

        // The five steps of the delivery journey shown on the tracking page.
        public static readonly string[] Steps = { "Order placed", "Confirmed", "Shipped", "Out for delivery", "Delivered" };

        public static int StepIndex(string status) => status switch
        {
            OrderStatuses.Pending => 0,
            OrderStatuses.Processing => 1,
            OrderStatuses.Shipped => 2,
            OrderStatuses.OutForDelivery => 3,
            OrderStatuses.Delivered => 4,
            OrderStatuses.Refunded => 4,
            _ => -1
        };

        // CSS class of a status pill.
        public static string StatusClass(string status) => status switch
        {
            OrderStatuses.Pending => "st-pending",
            OrderStatuses.Processing => "st-processing",
            OrderStatuses.Shipped => "st-shipped",
            OrderStatuses.OutForDelivery => "st-out",
            OrderStatuses.Delivered => "st-delivered",
            OrderStatuses.Cancelled => "st-cancelled",
            OrderStatuses.Refunded => "st-refunded",
            _ => "st-pending"
        };
    }
}
