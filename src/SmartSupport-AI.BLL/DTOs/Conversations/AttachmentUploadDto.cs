using System;
using System.Collections.Generic;
using System.Text;

namespace SmartSupport_AI.BLL.DTOs.Conversations
{
    public class AttachmentUploadDto
    {
        public Stream FileStream { get; set; } = null!; //contains the actual file data

        public string FileName { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;

        public long FileSize { get; set; }
    }
}
