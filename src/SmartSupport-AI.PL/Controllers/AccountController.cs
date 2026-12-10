using Microsoft.AspNetCore.Mvc;

namespace SmartSupport_AI.PL.Controllers
{
    // Pages only. Sign in / sign up / sign out are performed by Controllers/Api/AuthApiController.
    public class AccountController : Controller
    {
        public IActionResult SignIn() =>
            User.Identity?.IsAuthenticated == true ? HomeController.RedirectToDashboard(User) : View();

        public IActionResult SignUp() =>
            User.Identity?.IsAuthenticated == true ? HomeController.RedirectToDashboard(User) : View();

        public IActionResult ForgotPassword() => View();

        public IActionResult AccessDenied() =>
            User.Identity?.IsAuthenticated == true ? HomeController.RedirectToDashboard(User) : RedirectToAction(nameof(SignIn));
    }
}
