using SmartSupport_AI.BLL.DTOs.Conversations;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartSupport_AI.BLL.Services.Interfaces.Conversations
{
    public interface IAttachmentService
    {
        Task<List<AttachmentDto>?> UploadAttachmentsAsync(
             int conversationId,
             int messageId,
             int customerId,
             List<AttachmentUploadDto> files);

        Task<List<AttachmentDto>?> GetMessageAttachmentsAsync(int messageId,int customerId);
    }
}
