using SmartSupport_AI.BLL.DTOs.Users;

namespace SmartSupport_AI.PL.Models
{
    public sealed record ProfileViewModel(
        UserProfileDto Account,
        string Roles,
        string DashboardController,
        CustomerProfileDto? Customer,
        SupportAgentProfileDto? Agent)
    {
        public string FullName => Account.FullName;
    }
}
