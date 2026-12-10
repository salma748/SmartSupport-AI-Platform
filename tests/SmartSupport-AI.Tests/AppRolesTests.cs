using SmartSupport_AI.PL.Infrastructure;
using Xunit;

namespace SmartSupport_AI.Tests
{
    public class AppRolesTests
    {
        [Theory]
        [InlineData("Customer", "CUSTOMER")]
        [InlineData("SupportAgent", "AGENT")]
        [InlineData("Administrator", "ADMIN")]
        public void ToClientRole_maps_identity_roles_to_frontend_keys(string identityRole, string expected)
        {
            Assert.Equal(expected, AppRoles.ToClientRole(identityRole));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Something else")]
        public void ToClientRole_returns_empty_for_unknown_roles(string? identityRole)
        {
            Assert.Equal(string.Empty, AppRoles.ToClientRole(identityRole));
        }
    }
}
