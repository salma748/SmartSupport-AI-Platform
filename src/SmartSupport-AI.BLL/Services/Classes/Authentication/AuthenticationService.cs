using Microsoft.AspNetCore.Identity;
using SmartSupport_AI.BLL.Services.Interfaces.Authentication;
using SmartSupport_AI.BLL.DTOs.Authentication;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces.Users;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartSupport_AI.BLL.Services.Classes.Authentication
{
    public class AuthenticationService : IAuthenticationService
    {
        private readonly UserManager<User> _userManager;
        private readonly ICustomerRepository _customerRepository;

        private readonly SignInManager<User> _signInManager;

        public AuthenticationService(UserManager<User> userManager,ICustomerRepository customerRepository,SignInManager<User> signInManager)
        {
            _userManager = userManager;
            _customerRepository = customerRepository;
            _signInManager = signInManager;
        }

        public async Task<IdentityResultDto> RegisterCustomerAsync(RegisterDto dto)
        {
            var result = new IdentityResultDto();

            var user = new User
            {
                FullName = dto.FullName.Trim(),  //trim removes whitespace from the beginning and end of a string
                UserName = dto.Email.Trim(),
                Email = dto.Email.Trim(),
                PhoneNumber = dto.PhoneNumber?.Trim(),
                Status = "Active",
                CreatedAt = DateTime.UtcNow
            };

            var createUserResult = await _userManager.CreateAsync(user,dto.Password);

            if (!createUserResult.Succeeded)
            {
                result.Errors = createUserResult.Errors
                    .Select(e => e.Description)
                    .ToList();

                return result;
            }

            var roleResult = await _userManager.AddToRoleAsync(user,"Customer");

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);

                result.Errors = roleResult.Errors
                    .Select(e => e.Description)
                    .ToList();

                return result;
            }

            var customer = new Customer
            {
                UserId = user.Id,
                PreferredLanguage = dto.PreferredLanguage,
                RegisteredAt = DateTime.UtcNow
            };

            try
            {
                _customerRepository.Add(customer);
                await _customerRepository.SaveChangesAsync();
            }
            catch
            {
                await _userManager.DeleteAsync(user);
                throw;
            }

            result.Succeeded = true;
            return result;
        }

        public async Task<IdentityResultDto> LoginAsync(LoginDto dto)
        {
            var result = new IdentityResultDto();

            var user = await _userManager.FindByEmailAsync(dto.Email.Trim());

            if (user == null)
            {
                result.Errors.Add("Invalid email or password.");
                return result;
            }

            if (string.Equals(user.Status, "Blocked", StringComparison.OrdinalIgnoreCase))
            {
                result.Errors.Add("This account has been blocked. Contact support.");
                return result;
            }

            var signInResult = await _signInManager.PasswordSignInAsync(
                user,
                dto.Password,
                isPersistent: dto.RememberMe,
                lockoutOnFailure: false);

            if (!signInResult.Succeeded)
            {
                result.Errors.Add("Invalid email or password.");
                return result;
            }

            result.Succeeded = true;
            return result;
        }

        public async Task LogoutAsync()
        {
            await _signInManager.SignOutAsync();
        }
    }
}
