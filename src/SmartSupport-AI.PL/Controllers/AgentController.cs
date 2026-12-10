using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers
{
    [Authorize(Roles = AppRoles.SupportAgent)]
    public class AgentController : Controller
    {
        public IActionResult Index() => View();
    }
}
