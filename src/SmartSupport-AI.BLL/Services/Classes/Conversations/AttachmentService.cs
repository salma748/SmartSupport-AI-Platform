using SmartSupport_AI.BLL.DTOs.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartSupport_AI.BLL.Services.Classes.Conversations
{
    public class AttachmentService : IAttachmentService
    {
        private readonly IAttachmentRepository _attachmentRepository;
        private readonly IConversationRepository _conversationRepository;
        private readonly IMessageRepository _messageRepository;
        private readonly IGenericRepository<Customer> _customerRepository;
        private readonly IFileStorageService _fileStorageService;

        public AttachmentService(
            IAttachmentRepository attachmentRepository,
            IConversationRepository conversationRepository,
            IMessageRepository messageRepository,
            IGenericRepository<Customer> customerRepository,
            IFileStorageService fileStorageService)
        {
            _attachmentRepository = attachmentRepository;
            _conversationRepository = conversationRepository;
            _messageRepository = messageRepository;
            _customerRepository = customerRepository;
            _fileStorageService = fileStorageService;
        }

        public async Task<List<AttachmentDto>?> UploadAttachmentsAsync(
            int conversationId,
            int messageId,
            int customerId,
            List<AttachmentUploadDto> files)
        {
            if (files == null || files.Count == 0)
                throw new ArgumentException("At least one file must be provided.");

            var conversation = await _conversationRepository.GetByIdAsync(conversationId);

            if (conversation == null || conversation.CustomerId != customerId)
                return null;

            var message = await _messageRepository.GetByIdAsync(messageId);

            if (message == null ||message.ConversationId != conversationId ||message.CustomerId != customerId)
            {
                return null;
            }

            var customer = await _customerRepository.GetByIdAsync(customerId);

            if (customer == null)
                return null;

            const long maxFileSize = 10 * 1024 * 1024;

            var allowedExtensions = new[] { ".pdf", ".png", ".jpg", ".jpeg" };

            foreach (var file in files)
            {
                if (file.FileStream == null || !file.FileStream.CanRead)
                    throw new ArgumentException("Invalid file stream.");

                if (string.IsNullOrWhiteSpace(file.FileName))
                    throw new ArgumentException("File name cannot be empty.");

                if (file.FileSize <= 0 || file.FileSize > maxFileSize)
                    throw new ArgumentException(
                        "Each file must be between 1 byte and 10 MB.");

                var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(extension))
                    throw new ArgumentException($"File type is not supported: {file.FileName}");
            }

            var savedFilePaths = new List<string>();
            var attachments = new List<Attachment>();

            try
            {
                foreach (var file in files)
                {
                    var filePath = await _fileStorageService.SaveFileAsync(
                        file.FileStream,
                        file.FileName,
                        file.ContentType);

                    savedFilePaths.Add(filePath);

                    var attachment = new Attachment
                    {
                        MessageId = messageId,
                        TicketId = null,
                        UploadedBy = customer.UserId,
                        FileName = Path.GetFileName(file.FileName),
                        FileType = file.ContentType,
                        FilePath = filePath,
                        FileSize = file.FileSize,
                        UploadedAt = DateTime.UtcNow
                    };

                    attachments.Add(attachment);
                }

                foreach (var attachment in attachments)
                {
                    _attachmentRepository.Add(attachment);
                }

                await _attachmentRepository.SaveChangesAsync();

                return attachments.Select(a => new AttachmentDto
                {
                    AttachmentId = a.AttachmentId,
                    MessageId = a.MessageId!.Value,
                    FileName = a.FileName,
                    FileType = a.FileType,
                    FileSize = a.FileSize,
                    UploadedAt = a.UploadedAt
                }).ToList();
            }
            catch
            {
                foreach (var filePath in savedFilePaths)
                {
                    await _fileStorageService.DeleteFileAsync(filePath);
                }

                throw;
            }
        }

        public async Task<List<AttachmentDto>?> GetMessageAttachmentsAsync(int messageId,int customerId)
        {
            var message = await _messageRepository.GetByIdAsync(messageId);

            if (message == null)
                return null;

            var conversation = await _conversationRepository.GetByIdAsync(message.ConversationId);

            if (conversation == null || conversation.CustomerId != customerId)
            {
                return null;
            }

            var attachments = await _attachmentRepository
                .GetByMessageIdAsync(messageId);

            return attachments.Select(a => new AttachmentDto
            {
                AttachmentId = a.AttachmentId,
                MessageId = a.MessageId!.Value,
                FileName = a.FileName,
                FileType = a.FileType,
                FileSize = a.FileSize,
                UploadedAt = a.UploadedAt
            }).ToList();
        }
    }
}
