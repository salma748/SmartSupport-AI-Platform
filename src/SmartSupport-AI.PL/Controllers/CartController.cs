using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.PL.Infrastructure;
using SmartSupport_AI.PL.Models;

namespace SmartSupport_AI.PL.Controllers
{
    // The cart works for guests too; signing in is only needed at checkout.
    [Authorize(Policy = CartSession.AccessPolicy)]
    public class CartController : Controller
    {
        private readonly IStoreService _store;

        public CartController(IStoreService store)
        {
            _store = store;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var lines = await _store.GetCartLinesAsync(CartSession.Get(HttpContext));
            return View(new CartViewModel { Lines = lines });
        }

        [HttpPost]
        public async Task<IActionResult> Add(int productId, int quantity = 1, string? returnUrl = null)
        {
            var product = await _store.GetProductAsync(productId);
            if (product == null) return NotFound();

            var cart = CartSession.Get(HttpContext);
            var entry = cart.FirstOrDefault(e => e.ProductId == productId);
            var wanted = Math.Max(1, quantity) + (entry?.Quantity ?? 0);
            var allowed = Math.Min(Math.Min(wanted, CartSession.MaxPerItem), product.Stock);

            if (allowed <= 0)
            {
                TempData["Error"] = $"\"{product.Name}\" is out of stock.";
            }
            else
            {
                if (entry == null) cart.Add(new() { ProductId = productId, Quantity = allowed });
                else entry.Quantity = allowed;

                CartSession.Save(HttpContext, cart);
                TempData["Message"] = allowed < wanted
                    ? $"Added \"{product.Name}\" - that is the most we can offer right now."
                    : $"Added \"{product.Name}\" to your cart.";
            }

            return LocalRedirectOr(returnUrl, "Index", "Cart");
        }

        [HttpPost]
        public async Task<IActionResult> Update(int productId, int quantity)
        {
            var cart = CartSession.Get(HttpContext);
            var entry = cart.FirstOrDefault(e => e.ProductId == productId);

            if (entry != null)
            {
                var product = await _store.GetProductAsync(productId);
                if (quantity <= 0 || product == null) cart.Remove(entry);
                else entry.Quantity = Math.Min(Math.Min(quantity, CartSession.MaxPerItem), product.Stock);
                CartSession.Save(HttpContext, cart);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public IActionResult Remove(int productId)
        {
            var cart = CartSession.Get(HttpContext);
            cart.RemoveAll(e => e.ProductId == productId);
            CartSession.Save(HttpContext, cart);
            return RedirectToAction(nameof(Index));
        }

        private IActionResult LocalRedirectOr(string? returnUrl, string action, string controller) =>
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction(action, controller);
    }
}
