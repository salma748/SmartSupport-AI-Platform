namespace SmartSupport_AI.PL.Infrastructure
{
    /// <summary>
    /// Identity role names created by Program.cs, and the role keys the frontend uses.
    /// </summary>
    public static class AppRoles
    {
        public const string Customer = "Customer";
        public const string SupportAgent = "SupportAgent";
        public const string Administrator = "Administrator";

        // Maps the Identity role to the key used by wwwroot/js/config.js (CUSTOMER / AGENT / ADMIN).
        public static string ToClientRole(string? identityRole) => identityRole switch
        {
            Administrator => "ADMIN",
            SupportAgent => "AGENT",
            Customer => "CUSTOMER",
            _ => string.Empty
        };
    }
}
