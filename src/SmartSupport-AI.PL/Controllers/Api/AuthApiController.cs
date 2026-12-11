using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.DTOs.Authentication;
using SmartSupport_AI.BLL.Services.Interfaces.Authentication;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers.Api
{
    [Route("api/auth")]
    public class AuthApiController : ApiControllerBase
    {
        private readonly IAuthenticationService _authenticationService;
        private readonly UserManager<User> _userManager;

        public AuthApiController(IAuthenticationService authenticationService, UserManager<User> userManager)
        {
            _authenticationService = authenticationService;
            _userManager = userManager;
        }

        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            var wasGuest = User.Identity?.IsAuthenticated != true;
            var result = await _authenticationService.LoginAsync(dto);

            if (!result.Succeeded)
            {
                return Fail(StatusCodes.Status401Unauthorized,
                    result.Errors.FirstOrDefault() ?? "Invalid email or password.");
            }

            var user = await _userManager.FindByEmailAsync(dto.Email.Trim());
            if (user == null)
            {
                return Fail(StatusCodes.Status401Unauthorized, "Invalid email or password.");
            }

            // Identity has installed the new principal on this request.
            CartSession.OnSignIn(HttpContext, wasGuest);
            return Ok(new { success = true, user = await BuildUserAsync(user) });
        }

        [HttpPost("register")]
        [AllowAnonymous]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            var result = await _authenticationService.RegisterCustomerAsync(dto);

            if (!result.Succeeded)
            {
                var message = result.Errors.FirstOrDefault() ?? "Registration failed.";
                return StatusCode(StatusCodes.Status400BadRequest,
                    new { success = false, message, errors = result.Errors });
            }

            return StatusCode(StatusCodes.Status201Created,
                new { success = true, message = "Account created. You can now sign in." });
        }

        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await _authenticationService.LogoutAsync();
            CartSession.Clear(HttpContext.Session);
            return Ok(new { success = true });
        }

        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> Me()
        {
            var user = await _userManager.FindByIdAsync(CurrentUserId.ToString());
            if (user == null)
            {
                return Fail(StatusCodes.Status401Unauthorized, "Not signed in.");
            }

            return Ok(new { success = true, user = await BuildUserAsync(user) });
        }

        private async Task<object> BuildUserAsync(User user)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var identityRole = roles.FirstOrDefault();

            return new
            {
                userId = user.Id,
                fullName = user.FullName,
                email = user.Email,
                role = AppRoles.ToClientRole(identityRole)
            };
        }
    }
}
