using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.DTOs.Conversations;
using SmartSupport_AI.BLL.DTOs.Orders;
using SmartSupport_AI.BLL.Services.Interfaces.AI;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.KnowledgeBase;
using SmartSupport_AI.BLL.Services.Interfaces.Orders;
using SmartSupport_AI.BLL.Services.Interfaces.Tickets;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers.Api
{
    [Route("api/customer")]
    [Authorize(Roles = AppRoles.Customer)]
    public class CustomerApiController : ApiControllerBase
    {
        private const string PublishedStatus = "Published";

        private readonly ICustomerService _customerService;
        private readonly IUserService _userService;
        private readonly IConversationService _conversationService;
        private readonly IMessageService _messageService;
        private readonly IAIAgentService _aiAgentService;
        private readonly IOrderService _orderService;
        private readonly ITicketService _ticketService;
        private readonly IRefundService _refundService;
        private readonly IKnowledgeArticleService _articleService;
        private readonly IGenericRepository<KnowledgeArticle> _articleRepository;
        private readonly ILogger<CustomerApiController> _logger;

        public CustomerApiController(
            ICustomerService customerService,
            IUserService userService,
            IConversationService conversationService,
            IMessageService messageService,
            IAIAgentService aiAgentService,
            IOrderService orderService,
            ITicketService ticketService,
            IRefundService refundService,
            IKnowledgeArticleService articleService,
            IGenericRepository<KnowledgeArticle> articleRepository,
            ILogger<CustomerApiController> logger)
        {
            _customerService = customerService;
            _userService = userService;
            _conversationService = conversationService;
            _messageService = messageService;
            _aiAgentService = aiAgentService;
            _orderService = orderService;
            _ticketService = ticketService;
            _refundService = refundService;
            _articleService = articleService;
            _articleRepository = articleRepository;
            _logger = logger;
        }

        // The customer id is always resolved from the authenticated user, never taken from the request.
        private async Task<int?> GetCustomerIdAsync()
        {
            var customer = await _customerService.GetByUserIdAsync(CurrentUserId);
            return customer?.CustomerId;
        }

        [HttpGet("profile")]
        public async Task<IActionResult> Profile()
        {
            var customer = await _customerService.GetByUserIdAsync(CurrentUserId);
            var user = await _userService.GetProfileAsync(CurrentUserId);

            if (customer == null || user == null)
            {
                return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");
            }

            return Ok(new
            {
                fullName = user.FullName,
                email = user.Email,
                preferredLanguage = customer.PreferredLanguage
            });
        }

        [HttpGet("orders")]
        public async Task<IActionResult> Orders()
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var orders = await _orderService.GetOrdersByCustomerAsync(customerId.Value);
            return Ok(orders.OrderByDescending(o => o.PlacedAt));
        }

        [HttpGet("conversations")]
        public async Task<IActionResult> Conversations()
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var conversations = await _conversationService.GetCustomerConversationsAsync(customerId.Value);
            return Ok(conversations.OrderByDescending(c => c.StartedAt));
        }

        [HttpPost("conversations")]
        public async Task<IActionResult> CreateConversation()
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var conversation = await _conversationService.CreateConversationAsync(customerId.Value);
            return StatusCode(StatusCodes.Status201Created, conversation);
        }

        [HttpGet("conversations/{conversationId:int}/messages")]
        public async Task<IActionResult> Messages(int conversationId)
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var messages = await _messageService.GetConversationMessagesAsync(conversationId, customerId.Value);
            if (messages == null) return Fail(StatusCodes.Status404NotFound, "Conversation not found.");

            return Ok(messages.OrderBy(m => m.SequenceNo));
        }

        public class SendMessageRequest
        {
            [System.ComponentModel.DataAnnotations.Required]
            [System.ComponentModel.DataAnnotations.MaxLength(4000)]
            public string Content { get; set; } = string.Empty;
        }

        // Same flow as ChatHub.SendMessage (save customer message, then AI reply), over plain HTTP.
        [HttpPost("conversations/{conversationId:int}/messages")]
        public async Task<IActionResult> SendMessage(int conversationId, [FromBody] SendMessageRequest request, CancellationToken cancellationToken)
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var content = request.Content.Trim();
            if (content.Length == 0) return Fail(StatusCodes.Status400BadRequest, "Message cannot be empty.");

            var message = await _messageService.SendMessageAsync(
                customerId.Value,
                new SendMessageDto { ConversationId = conversationId, Content = content });

            if (message == null) return Fail(StatusCodes.Status404NotFound, "Conversation not found.");

            MessageDto? reply = null;
            int? ticketId = null;
            var aiUnavailable = false;

            try
            {
                var aiReply = await _aiAgentService.ReplyAsync(conversationId, customerId.Value, message.MessageId, cancellationToken);
                reply = aiReply?.Message;
                ticketId = aiReply?.TicketId;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The customer's message is already saved; report that the assistant could not answer.
                _logger.LogError(ex, "AI reply failed for conversation {ConversationId}", conversationId);
                aiUnavailable = true;
            }

            return Ok(new { success = true, message, reply, ticketId, aiUnavailable });
        }

        [HttpPost("conversations/{conversationId:int}/close")]
        public async Task<IActionResult> CloseConversation(int conversationId)
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var closed = await _conversationService.CloseConversationAsync(conversationId, customerId.Value);
            return closed ? Ok(new { success = true }) : Fail(StatusCodes.Status404NotFound, "Conversation not found.");
        }

        // There is no "tickets by customer" service method, so tickets are read through ITicketService
        // and kept only when they belong to one of this customer's conversations.
        [HttpGet("tickets")]
        public async Task<IActionResult> Tickets()
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var conversationIds = (await _conversationService.GetCustomerConversationsAsync(customerId.Value))
                .Select(c => c.ConversationId)
                .ToHashSet();

            var tickets = new List<BLL.DTOs.Tickets.TicketDto>();
            foreach (var status in new[] { TicketStatuses.Open, TicketStatuses.InProgress, TicketStatuses.Resolved, TicketStatuses.Closed })
            {
                tickets.AddRange((await _ticketService.GetTicketsByStatusAsync(status))
                    .Where(t => conversationIds.Contains(t.ConversationId)));
            }

            // Internal notes and assignments are deliberately not exposed to customers.
            return Ok(tickets.OrderByDescending(t => t.CreatedAt));
        }

        [HttpGet("articles")]
        public async Task<IActionResult> Articles()
        {
            var articles = await _articleRepository.GetAllAsync();
            return Ok(articles
                .Where(a => string.Equals(a.Status, PublishedStatus, StringComparison.OrdinalIgnoreCase))
                .OrderBy(a => a.Title)
                .Select(a => new { a.ArticleId, a.CategoryId, a.Title, a.UpdatedAt }));
        }

        [HttpGet("articles/{articleId:int}")]
        public async Task<IActionResult> Article(int articleId)
        {
            var article = await _articleService.GetByIdAsync(articleId);

            // Customers may only read published articles.
            if (article == null || !string.Equals(article.Status, PublishedStatus, StringComparison.OrdinalIgnoreCase))
            {
                return Fail(StatusCodes.Status404NotFound, "Article not found.");
            }

            return Ok(article);
        }

        // ---- Refunds (eligibility is decided by RefundService, never by the browser) ----------

        [HttpGet("refunds")]
        public async Task<IActionResult> Refunds()
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var orderNumbers = (await _orderService.GetOrdersByCustomerAsync(customerId.Value))
                .ToDictionary(o => o.OrderId, o => o.OrderNumber);

            var refunds = await _refundService.GetRefundsByCustomerAsync(customerId.Value);

            return Ok(refunds.OrderByDescending(r => r.InitiatedAt).Select(r => new
            {
                r.RefundId,
                orderNumber = orderNumbers.TryGetValue(r.OrderId, out var number) ? number : string.Empty,
                r.Amount,
                r.Reason,
                r.Status,
                r.InitiatedAt
            }));
        }

        public class CreateRefundBody
        {
            [System.ComponentModel.DataAnnotations.Required]
            public string OrderNumber { get; set; } = string.Empty;

            public int ConversationId { get; set; }

            public decimal Amount { get; set; }

            [System.ComponentModel.DataAnnotations.Required]
            [System.ComponentModel.DataAnnotations.MaxLength(1000)]
            public string Reason { get; set; } = string.Empty;
        }

        [HttpPost("refunds")]
        public async Task<IActionResult> RequestRefund([FromBody] CreateRefundBody request)
        {
            var customerId = await GetCustomerIdAsync();
            if (customerId == null) return Fail(StatusCodes.Status404NotFound, "Customer profile was not found.");

            var refund = await _refundService.RequestRefundAsync(new CreateRefundRequestDto
            {
                OrderNumber = request.OrderNumber,
                CustomerId = customerId.Value,
                ConversationId = request.ConversationId,
                Amount = request.Amount,
                Reason = request.Reason
            });

            return StatusCode(StatusCodes.Status201Created, new { success = true, refund });
        }
    }
}
