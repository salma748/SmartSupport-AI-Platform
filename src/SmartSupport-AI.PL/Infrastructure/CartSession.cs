using System.Security.Claims;
using System.Text.Json;
using SmartSupport_AI.BLL.DTOs.Store;

namespace SmartSupport_AI.PL.Infrastructure
{
    // A browser session holds one cart, scoped to the guest or Customer who owns it.
    // Prices and names are always read fresh from the database when the cart is shown.
    public static class CartSession
    {
        private const string Key = "cart";
        private const string GuestOwner = "guest";
        public const string AccessPolicy = "StoreCart";
        public const int MaxPerItem = 10;

        private sealed record StoredCart(string Owner, List<CartEntry> Entries);

        public static bool CanUseCart(ClaimsPrincipal user) => GetOwner(user) is not null;

        public static List<CartEntry> Get(HttpContext context)
        {
            var owner = GetOwner(context.User);
            if (owner is null) return [];

            var cart = Read(context.Session);
            return cart?.Owner == owner ? cart.Entries ?? [] : [];
        }

        public static void Save(HttpContext context, List<CartEntry> entries)
        {
            var owner = GetOwner(context.User);
            if (owner is not null)
                context.Session.SetString(Key, JsonSerializer.Serialize(new StoredCart(owner, entries)));
        }

        public static void OnSignIn(HttpContext context, bool wasGuest)
        {
            var owner = GetOwner(context.User);
            var previous = Read(context.Session);

            if (owner is null || owner == GuestOwner || previous is null)
            {
                Clear(context.Session);
                return;
            }

            if (previous.Owner == owner) return;

            if (wasGuest && previous.Owner == GuestOwner && previous.Entries is not null)
                Save(context, previous.Entries);
            else
                Clear(context.Session);
        }

        public static void Clear(ISession session) => session.Remove(Key);

        public static int Count(HttpContext context) => Get(context).Sum(e => e.Quantity);

        private static StoredCart? Read(ISession session)
        {
            var json = session.GetString(Key);
            if (string.IsNullOrEmpty(json)) return null;

            // Legacy carts stored a bare list with no verifiable owner.
            try { return JsonSerializer.Deserialize<StoredCart>(json); }
            catch (JsonException) { return null; }
        }

        private static string? GetOwner(ClaimsPrincipal user)
        {
            if (user.Identity?.IsAuthenticated != true) return GuestOwner;
            if (!user.IsInRole(AppRoles.Customer) || user.IsInRole(AppRoles.Administrator) ||
                user.IsInRole(AppRoles.SupportAgent)) return null;

            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            return string.IsNullOrEmpty(userId) ? null : $"customer:{userId}";
        }
    }
}
