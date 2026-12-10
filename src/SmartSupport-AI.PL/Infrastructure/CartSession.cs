using System.Text.Json;
using SmartSupport_AI.BLL.DTOs.Store;

namespace SmartSupport_AI.PL.Infrastructure
{
    // The shopping cart lives in the user's session (product id + quantity only).
    // Prices and names are always read fresh from the database when the cart is shown.
    public static class CartSession
    {
        private const string Key = "cart";
        public const int MaxPerItem = 10;

        public static List<CartEntry> Get(ISession session)
        {
            var json = session.GetString(Key);
            if (string.IsNullOrEmpty(json)) return new List<CartEntry>();

            try { return JsonSerializer.Deserialize<List<CartEntry>>(json) ?? new List<CartEntry>(); }
            catch (JsonException) { return new List<CartEntry>(); }
        }

        public static void Save(ISession session, List<CartEntry> cart) =>
            session.SetString(Key, JsonSerializer.Serialize(cart));

        public static void Clear(ISession session) => session.Remove(Key);

        public static int Count(ISession session) => Get(session).Sum(e => e.Quantity);
    }
}
