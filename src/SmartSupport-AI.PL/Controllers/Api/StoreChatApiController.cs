using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.DTOs.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.AI;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers.Api
{
    // The small chat API used by the chat bubble on every store page.
    //
    //   GET  /api/store-chat       -> { conversationId, messages[] }   (the customer's current open chat, if any)
    //   POST /api/store-chat       -> { conversationId, message, reply, ticketId, aiUnavailable }
    //                                 body: { "content": "Where is my order BA-100005?" }
    //   POST /api/store-chat/new   -> closes the current chat so the next message starts a fresh one
    //
    // The customer is always taken from the sign-in cookie. The chat itself (AI answers, hand-over to a
    // human agent, tickets) is the same SmartSupport engine used by the support dashboard.
    [Route("api/store-chat")]
    [Authorize(Roles = AppRoles.Customer)]
    public class StoreChatApiController : ApiControllerBase
    {
        private const string ActiveStatus = "Active";

        private readonly ICustomerService _customerService;
        private readonly IConversationService _conversationService;
        private readonly IMessageService _messageService;
        private readonly IAIAgentService _aiAgentService;
        private readonly ILogger<StoreChatApiController> _logger;

        public StoreChatApiController(
            ICustomerService customerService,
            IConversationService conversationService,
            IMessageService messageService,
            IAIAgentService aiAgentService,
            ILogger<StoreChatApiController> logger)
        {
            _customerService = customerService;
            _conversationService = conversationService;
            _messageService = messageService;
            _aiAgentService = aiAgentService;
            _logger = logger;
        }

        public class ChatRequest
        {
            [Required]
            [MaxLength(4000)]
            public string Content { get; set; } = string.Empty;
        }

        [HttpGet]
        public async Task<IActionResult> Current()
        {
            var customer = await _customerService.GetByUserIdAsync(CurrentUserId);
            if (customer == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var conversations = await _conversationService.GetCustomerConversationsAsync(customer.CustomerId);
            var current = conversations.Where(c => c.Status == ActiveStatus).OrderByDescending(c => c.StartedAt).FirstOrDefault();
            if (current == null) return Ok(new { conversationId = (int?)null, messages = Array.Empty<MessageDto>() });

            var messages = await _messageService.GetConversationMessagesAsync(current.ConversationId, customer.CustomerId);
            return Ok(new { conversationId = (int?)current.ConversationId, messages = (messages ?? new()).OrderBy(m => m.SequenceNo) });
        }

        [HttpPost]
        public async Task<IActionResult> Send([FromBody] ChatRequest request, CancellationToken cancellationToken)
        {
            var customer = await _customerService.GetByUserIdAsync(CurrentUserId);
            if (customer == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var content = request.Content.Trim();
            if (content.Length == 0) return Fail(StatusCodes.Status400BadRequest, "Message cannot be empty.");

            // Continue the open chat or start a new one.
            var conversations = await _conversationService.GetCustomerConversationsAsync(customer.CustomerId);
            var current = conversations.Where(c => c.Status == ActiveStatus).OrderByDescending(c => c.StartedAt).FirstOrDefault()
                          ?? await _conversationService.CreateConversationAsync(customer.CustomerId);

            var message = await _messageService.SendMessageAsync(
                customer.CustomerId,
                new SendMessageDto { ConversationId = current.ConversationId, Content = content });

            if (message == null) return Fail(StatusCodes.Status404NotFound, "Conversation not found.");

            MessageDto? reply = null;
            int? ticketId = null;
            var aiUnavailable = false;

            try
            {
                var aiReply = await _aiAgentService.ReplyAsync(current.ConversationId, customer.CustomerId, message.MessageId, cancellationToken);
                reply = aiReply?.Message;
                ticketId = aiReply?.TicketId;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "AI reply failed for conversation {ConversationId}", current.ConversationId);
                aiUnavailable = true;
            }

            return Ok(new { success = true, conversationId = current.ConversationId, message, reply, ticketId, aiUnavailable });
        }

        [HttpPost("new")]
        public async Task<IActionResult> StartNew()
        {
            var customer = await _customerService.GetByUserIdAsync(CurrentUserId);
            if (customer == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var conversations = await _conversationService.GetCustomerConversationsAsync(customer.CustomerId);
            foreach (var open in conversations.Where(c => c.Status == ActiveStatus))
                await _conversationService.CloseConversationAsync(open.ConversationId, customer.CustomerId);

            return Ok(new { success = true });
        }
    }
}
