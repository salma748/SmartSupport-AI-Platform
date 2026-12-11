using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.DTOs.Users;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.PL.Infrastructure;
using SmartSupport_AI.PL.Models;

namespace SmartSupport_AI.PL.Controllers
{
    [Authorize(Roles = AppRoles.Customer + "," + AppRoles.SupportAgent + "," + AppRoles.Administrator)]
    [Route("Profile")]
    public class ProfileController(
        UserManager<User> userManager,
        IUserService users,
        ICustomerService customers,
        ISupportAgentService agents) : Controller
    {
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await userManager.GetUserAsync(User);
            return user is null ? NotFound() : await ShowProfileAsync(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update([FromForm] string? fullName)
        {
            var user = await userManager.GetUserAsync(User);
            if (user is null) return NotFound();

            fullName = fullName?.Trim();
            if (string.IsNullOrEmpty(fullName))
                ModelState.AddModelError(nameof(ProfileViewModel.FullName), "Enter your full name.");
            else if (fullName.Length > UserProfileDto.FullNameMaxLength)
                ModelState.AddModelError(nameof(ProfileViewModel.FullName),
                    $"Full name must be {UserProfileDto.FullNameMaxLength} characters or fewer.");

            if (!ModelState.IsValid) return await ShowProfileAsync(user);
            if (await users.UpdateFullNameAsync(user.Id, fullName!) is null) return NotFound();

            TempData["ProfileSaved"] = "Your profile was updated.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<IActionResult> ShowProfileAsync(User user)
        {
            var profile = await users.GetProfileAsync(user.Id);
            if (profile is null) return NotFound();

            var roles = await userManager.GetRolesAsync(user);
            var roleNames = roles.Where(role => role is AppRoles.Customer or AppRoles.SupportAgent or AppRoles.Administrator)
                .Select(role => role == AppRoles.SupportAgent ? "Support Agent" : role);
            var customer = roles.Contains(AppRoles.Customer) ? await customers.GetByUserIdAsync(user.Id) : null;
            var agent = roles.Contains(AppRoles.SupportAgent) ? await agents.GetByUserIdAsync(user.Id) : null;
            var dashboard = User.IsInRole(AppRoles.Administrator) ? "Admin"
                : User.IsInRole(AppRoles.SupportAgent) ? "Agent" : "Customer";

            return View(nameof(Index), new ProfileViewModel(profile, string.Join(", ", roleNames), dashboard, customer, agent));
        }
    }
}
