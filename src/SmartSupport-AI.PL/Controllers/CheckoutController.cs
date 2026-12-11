using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.DTOs.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.PL.Infrastructure;
using SmartSupport_AI.PL.Models;

namespace SmartSupport_AI.PL.Controllers
{
    // Checkout: delivery details + cash on delivery. Only signed-in customers can place an order.
    [Authorize(Roles = AppRoles.Customer, Policy = CartSession.AccessPolicy)]
    public class CheckoutController : Controller
    {
        private readonly IStoreService _store;
        private readonly ICustomerService _customerService;
        private readonly IUserService _userService;

        public CheckoutController(IStoreService store, ICustomerService customerService, IUserService userService)
        {
            _store = store;
            _customerService = customerService;
            _userService = userService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var cart = await BuildCartAsync();
            if (cart.Lines.Count == 0) return RedirectToAction("Index", "Cart");

            // Pre-fill the form with what we know about the customer.
            var profile = await _userService.GetProfileAsync(CurrentUserId);
            var form = new CheckoutForm { FullName = profile?.FullName ?? string.Empty, Phone = profile?.Phone ?? string.Empty };

            return View(await BuildViewModelAsync(form, cart));
        }

        [HttpPost]
        public async Task<IActionResult> Place(CheckoutForm form)
        {
            var cart = await BuildCartAsync();
            if (cart.Lines.Count == 0) return RedirectToAction("Index", "Cart");

            if (!EgyptData.Governorates.Contains(form.Governorate))
                ModelState.AddModelError(nameof(form.Governorate), "Please choose your governorate from the list.");

            if (!ModelState.IsValid)
                return View("Index", await BuildViewModelAsync(form, cart));

            var customer = await _customerService.GetByUserIdAsync(CurrentUserId);
            if (customer == null) return Forbid();

            try
            {
                var order = await _store.PlaceOrderAsync(
                    customer.CustomerId,
                    new CheckoutDto
                    {
                        FullName = form.FullName,
                        Phone = form.Phone,
                        Governorate = form.Governorate,
                        City = form.City,
                        Address = form.Address
                    },
                    CartSession.Get(HttpContext));

                CartSession.Clear(HttpContext.Session);
                TempData["Message"] = $"Thank you! Your order {order.OrderNumber} was placed.";
                return RedirectToAction("Details", "Orders", new { orderNumber = order.OrderNumber });
            }
            catch (InvalidOperationException ex)
            {
                // For example: someone else bought the last piece while this customer was typing.
                var model = await BuildViewModelAsync(form, cart);
                model.Error = ex.Message;
                return View("Index", model);
            }
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        private async Task<CartViewModel> BuildCartAsync() =>
            new() { Lines = await _store.GetCartLinesAsync(CartSession.Get(HttpContext)) };

        private Task<CheckoutViewModel> BuildViewModelAsync(CheckoutForm form, CartViewModel cart) =>
            Task.FromResult(new CheckoutViewModel
            {
                Form = form,
                Cart = cart,
                ShippingFee = _store.GetShippingFee(form.Governorate, cart.Subtotal)
            });
    }
}
