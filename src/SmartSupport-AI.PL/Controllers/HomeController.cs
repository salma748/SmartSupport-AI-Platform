using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.PL.Infrastructure;
using SmartSupport_AI.PL.Models;

namespace SmartSupport_AI.PL.Controllers
{
    // The store's home page. (Sign-in redirects send staff to their dashboards.)
    public class HomeController : Controller
    {
        private readonly IStoreService _store;

        public HomeController(IStoreService store)
        {
            _store = store;
        }

        public async Task<IActionResult> Index()
        {
            var model = new HomeViewModel
            {
                Categories = await _store.GetCategoriesAsync(),
                Featured = await _store.GetFeaturedAsync(8),
                Newest = await _store.GetNewestAsync(8)
            };
            return View(model);
        }

        [Route("Home/Error")]
        public IActionResult Error()
        {
            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return Content("Something went wrong. Please go back and try again.");
        }

        // After sign-in: staff go to their dashboard, customers to the shop.
        internal static IActionResult RedirectToDashboard(ClaimsPrincipal user)
        {
            if (user.IsInRole(AppRoles.Administrator)) return new RedirectToActionResult("Index", "Admin", null);
            if (user.IsInRole(AppRoles.SupportAgent)) return new RedirectToActionResult("Index", "Agent", null);
            return new RedirectToActionResult("Index", "Home", null);
        }
    }
}
