using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Services.Classes.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.PL.Infrastructure;
using SmartSupport_AI.PL.Models;

namespace SmartSupport_AI.PL.Controllers
{
    // Back office of the shop for the administrator: move orders along their journey and manage stock.
    [Authorize(Roles = AppRoles.Administrator)]
    public class ManageController : Controller
    {
        private static readonly string[] PhotoExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long MaxPhotoBytes = 5 * 1024 * 1024;

        private readonly IStoreService _store;
        private readonly IWebHostEnvironment _env;

        public ManageController(IStoreService store, IWebHostEnvironment env)
        {
            _store = store;
            _env = env;
        }

        public async Task<IActionResult> Orders(string? status)
        {
            ViewBag.Status = status;
            return View(await _store.GetAllOrdersAsync(status));
        }

        public async Task<IActionResult> Order(int id)
        {
            var result = await _store.GetOrderForAdminAsync(id);
            if (result == null) return NotFound();
            return View(result);
        }

        [HttpPost]
        public async Task<IActionResult> SetStatus(int id, string status, string? location)
        {
            try
            {
                await _store.UpdateOrderStatusAsync(id, status, location);
                TempData["Message"] = $"Order moved to \"{status}\". The customer can see it on the tracking page.";
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction(nameof(Order), new { id });
        }

        public async Task<IActionResult> Products() => View(await _store.GetAllProductsAsync());

        [HttpPost]
        public async Task<IActionResult> SaveProduct(ManageProductForm form)
        {
            try
            {
                await _store.UpdateProductAsync(form.ProductId, form.Price, form.Stock, form.IsActive, form.IsFeatured);
                TempData["Message"] = "Product saved.";
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction(nameof(Products));
        }

        // Upload a real photo for a product. It is saved in wwwroot/img/products/uploads and the product points to it.
        [HttpPost]
        public async Task<IActionResult> SaveProductImage(int productId, IFormFile? photo)
        {
            try
            {
                if (photo == null || photo.Length == 0)
                    throw new ArgumentException("Please choose a photo first.");
                if (photo.Length > MaxPhotoBytes)
                    throw new ArgumentException("The photo is larger than 5 MB. Please choose a smaller one.");

                var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
                if (!PhotoExtensions.Contains(extension) || !photo.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Only JPG, PNG or WEBP photos are allowed.");

                var folder = Path.Combine(_env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot"), "img", "products", "uploads");
                Directory.CreateDirectory(folder);

                var fileName = $"p{productId}-{Guid.NewGuid():N}{extension}";
                await using (var stream = System.IO.File.Create(Path.Combine(folder, fileName)))
                {
                    await photo.CopyToAsync(stream);
                }

                await _store.UpdateProductImageAsync(productId, "/img/products/uploads/" + fileName);
                TempData["Message"] = "Photo updated.";
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction(nameof(Products));
        }
    }
}
