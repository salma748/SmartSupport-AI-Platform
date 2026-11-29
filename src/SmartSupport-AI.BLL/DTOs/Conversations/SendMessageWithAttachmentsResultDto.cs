using System;
using System.Collections.Generic;
using System.Text;

namespace SmartSupport_AI.BLL.DTOs.Conversations
{
    public class SendMessageWithAttachmentsResultDto
    {
        public MessageDto Message { get; set; } = null!;

        public List<AttachmentDto> Attachments { get; set; } = new();
    }
}
