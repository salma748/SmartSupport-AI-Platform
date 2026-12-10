using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers
{
    [Authorize(Roles = AppRoles.Customer)]
    public class CustomerController : Controller
    {
        public IActionResult Index() => View();
    }
}
