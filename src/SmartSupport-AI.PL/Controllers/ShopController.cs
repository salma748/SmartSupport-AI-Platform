using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.PL.Models;

namespace SmartSupport_AI.PL.Controllers
{
    // Product list (with category filter, search, sort, paging) and the product page.
    public class ShopController : Controller
    {
        private const int PageSize = 12;
        private readonly IStoreService _store;

        public ShopController(IStoreService store)
        {
            _store = store;
        }

        public async Task<IActionResult> Index(string? category, string? q, string? sort, int page = 1)
        {
            var model = new ShopViewModel
            {
                Categories = await _store.GetCategoriesAsync(),
                Result = await _store.SearchProductsAsync(category, q, sort, page, PageSize),
                Category = category,
                Search = q,
                Sort = sort
            };
            return View(model);
        }

        public async Task<IActionResult> Details(int id)
        {
            var product = await _store.GetProductAsync(id);
            if (product == null) return NotFound();

            return View(new ProductDetailsViewModel
            {
                Product = product,
                Related = await _store.GetRelatedAsync(product, 4)
            });
        }
    }
}
