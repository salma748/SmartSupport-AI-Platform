using System;
using System.Collections.Generic;
using System.Text;

namespace SmartSupport_AI.BLL.DTOs.Authentication
{
    public class IdentityResultDto
    {
        public bool Succeeded { get; set; }

        public List<string> Errors { get; set; } = new();
    }
}
