using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers.Api
{
    [ApiController]
    [ServiceFilter(typeof(ApiExceptionFilter))]
    public abstract class ApiControllerBase : ControllerBase
    {
        /// <summary>The Identity user id of the signed-in user (from the auth cookie).</summary>
        protected int CurrentUserId =>
            int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new InvalidOperationException("No signed-in user."));

        protected IActionResult Fail(int status, string message) =>
            StatusCode(status, new { success = false, message, errors = new[] { message } });
    }
}
