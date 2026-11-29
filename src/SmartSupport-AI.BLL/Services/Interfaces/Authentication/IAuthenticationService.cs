using SmartSupport_AI.BLL.DTOs.Authentication;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartSupport_AI.BLL.Services.Interfaces.Authentication
{
    public interface IAuthenticationService
    {
        Task<IdentityResultDto> RegisterCustomerAsync(RegisterDto dto);

        Task<IdentityResultDto> LoginAsync(LoginDto dto);

        Task LogoutAsync();
    }
}
