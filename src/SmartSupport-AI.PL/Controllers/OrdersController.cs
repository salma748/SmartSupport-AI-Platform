using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.PL.Infrastructure;
using SmartSupport_AI.PL.Models;

namespace SmartSupport_AI.PL.Controllers
{
    // "My orders" and order tracking.
    public class OrdersController : Controller
    {
        private readonly IStoreService _store;
        private readonly ICustomerService _customerService;

        public OrdersController(IStoreService store, ICustomerService customerService)
        {
            _store = store;
            _customerService = customerService;
        }

        [Authorize(Roles = AppRoles.Customer)]
        public async Task<IActionResult> Index()
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Forbid();

            return View(await _store.GetCustomerOrdersAsync(customerId.Value));
        }

        // The tracking page of one of my orders: a timeline of where the order is now.
        [Authorize(Roles = AppRoles.Customer)]
        public async Task<IActionResult> Details(string orderNumber)
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Forbid();

            var result = await _store.GetCustomerOrderTrackingAsync(orderNumber, customerId.Value);
            if (result == null) return NotFound();

            return View(result);
        }

        [HttpPost]
        [Authorize(Roles = AppRoles.Customer)]
        public async Task<IActionResult> Cancel(string orderNumber)
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Forbid();

            try
            {
                await _store.CancelOrderAsync(orderNumber, customerId.Value);
                TempData["Message"] = $"Order {orderNumber} was cancelled.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }

            return RedirectToAction(nameof(Details), new { orderNumber });
        }

        // Track one of my orders by its order number. Only the signed-in customer's own orders are found:
        // anyone else's order number gives "not found", so order numbers cannot be used to look up other people's orders.
        [HttpGet]
        [Authorize(Roles = AppRoles.Customer)]
        public IActionResult Track() => View(new TrackViewModel());

        [HttpPost]
        [Authorize(Roles = AppRoles.Customer)]
        public async Task<IActionResult> Track(TrackViewModel model)
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Forbid();

            model.Searched = true;
            if (!string.IsNullOrWhiteSpace(model.OrderNumber))
            {
                model.Result = await _store.GetCustomerOrderTrackingAsync(model.OrderNumber, customerId.Value);
            }
            return View(model);
        }

        private async Task<int?> GetCustomerIdAsync()
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var customer = await _customerService.GetByUserIdAsync(userId);
            return customer?.CustomerId;
        }
    }
}
