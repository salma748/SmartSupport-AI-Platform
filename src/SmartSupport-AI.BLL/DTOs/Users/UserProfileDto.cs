namespace SmartSupport_AI.BLL.DTOs.Users
{
    public class UserProfileDto
    {
        public const int FullNameMaxLength = 100;

        public int UserId { get; set; }

        public string FullName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string? Phone { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
