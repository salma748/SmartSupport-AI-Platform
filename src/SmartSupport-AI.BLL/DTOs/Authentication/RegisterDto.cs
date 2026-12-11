using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartSupport_AI.BLL.DTOs.Authentication
{
    public class RegisterDto
    {
        [Required]
        [MaxLength(100)]
        [RegularExpression(@".*\p{L}.*", ErrorMessage = "Name must contain at least one letter.")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(Password))]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Phone]
        public string? PhoneNumber { get; set; }

        public string PreferredLanguage { get; set; } = "English";
    }
}
