using Microsoft.AspNetCore.Identity;
using System;

namespace SmartSupport_AI.DAL.Entites
{
    public class User : IdentityUser<int> //because the ID is int
    {
        public string FullName { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public Administrator? Administrator { get; set; }

        public Customer? Customer { get; set; }

        public SupportAgent? SupportAgent { get; set; }
    }
}
