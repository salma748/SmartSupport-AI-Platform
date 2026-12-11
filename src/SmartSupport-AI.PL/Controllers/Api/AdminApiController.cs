using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.DTOs.Orders;
using SmartSupport_AI.BLL.Services.Interfaces.Orders;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces;
using SmartSupport_AI.DAL.Repositories.Interfaces.KnowledgeBase;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers.Api
{
    // Administration: overview, knowledge base, AI configuration, policies, activity log and refunds.
    // Where the BLL has no write service, changes go through the generic repository.
    [Route("api/admin")]
    [Authorize(Roles = AppRoles.Administrator)]
    public class AdminApiController : ApiControllerBase
    {
        private static readonly string[] ArticleStatuses = { "Draft", "Published", "Archived" };

        private static readonly string[] RefundStates =
        {
            RefundStatuses.Pending, RefundStatuses.Approved, RefundStatuses.Rejected,
            RefundStatuses.Completed, RefundStatuses.Failed, RefundStatuses.Cancelled
        };

        private readonly IGenericRepository<Conversation> _conversations;
        private readonly IGenericRepository<SupportTicket> _tickets;
        private readonly IGenericRepository<CustomerFeedback> _feedback;
        private readonly IGenericRepository<KnowledgeArticle> _articles;
        private readonly IGenericRepository<ArticleCategory> _categories;
        private readonly IGenericRepository<SystemPolicy> _policies;
        private readonly IGenericRepository<ActionLog> _logs;
        private readonly IGenericRepository<Administrator> _administrators;
        private readonly IGenericRepository<Order> _orders;
        private readonly UserManager<User> _userManager;
        private readonly IAIConfigurationRepository _aiConfigurations;
        private readonly IRefundService _refundService;

        public AdminApiController(
            IGenericRepository<Conversation> conversations,
            IGenericRepository<SupportTicket> tickets,
            IGenericRepository<CustomerFeedback> feedback,
            IGenericRepository<KnowledgeArticle> articles,
            IGenericRepository<ArticleCategory> categories,
            IGenericRepository<SystemPolicy> policies,
            IGenericRepository<ActionLog> logs,
            IGenericRepository<Administrator> administrators,
            IGenericRepository<Order> orders,
            IAIConfigurationRepository aiConfigurations,
            IRefundService refundService,
            UserManager<User> userManager)
        {
            _conversations = conversations;
            _tickets = tickets;
            _feedback = feedback;
            _articles = articles;
            _categories = categories;
            _policies = policies;
            _logs = logs;
            _administrators = administrators;
            _orders = orders;
            _aiConfigurations = aiConfigurations;
            _refundService = refundService;
            _userManager = userManager;
        }

        private async Task<int> GetAdminIdAsync()
        {
            var admin = (await _administrators.GetAllAsync()).FirstOrDefault(a => a.UserId == CurrentUserId);
            return admin?.AdminId ?? throw new InvalidOperationException("Administrator profile was not found.");
        }

        // ---- Overview ----------------------------------------------------------------------

        [HttpGet("overview")]
        public async Task<IActionResult> Overview()
        {
            var conversations = await _conversations.GetAllAsync();
            var tickets = await _tickets.GetAllAsync();
            var feedback = await _feedback.GetAllAsync();

            var total = conversations.Count;
            var closed = conversations.Count(c => c.Status == "Closed");
            var escalatedPercent = total == 0 ? 0 : Math.Round(100.0 * tickets.Count / total);
            var closedPercent = total == 0 ? 0 : Math.Round(100.0 * closed / total);
            double? averageRating = feedback.Count == 0 ? null : Math.Round(feedback.Average(f => (double)f.Rating), 1);

            // Conversations started per weekday over the last 7 days (UTC).
            var today = DateTime.UtcNow.Date;
            var week = Enumerable.Range(0, 7)
                .Select(i => today.AddDays(-6 + i))
                .Select(day => new
                {
                    label = day.ToString("ddd"),
                    count = conversations.Count(c => c.StartedAt.Date == day)
                })
                .ToList();

            return Ok(new
            {
                totalConversations = total,
                closedConversationsPercent = closedPercent,
                escalationsPercent = escalatedPercent,
                openTickets = tickets.Count(t => t.Status != TicketStatuses.Closed && t.Status != TicketStatuses.Resolved),
                averageRating,
                feedbackCount = feedback.Count,
                week
            });
        }
        [HttpGet("customers")]
        public async Task<IActionResult> Customers()
        {
            var customers = await _userManager.GetUsersInRoleAsync(AppRoles.Customer);

            return Ok(customers
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new
                {
                    userId = u.Id,
                    u.FullName,
                    u.Email,
                    u.Status,
                    u.CreatedAt
                }));
        }

        [HttpPost("customers/{userId:int}/block")]
        public async Task<IActionResult> BlockCustomer(int userId)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());

            if (user == null || !await _userManager.IsInRoleAsync(user, AppRoles.Customer))
                return NotFound();

            user.Status = "Blocked";
            var result = await _userManager.UpdateAsync(user);

            if (!result.Succeeded)
                return Fail(StatusCodes.Status400BadRequest, "Could not block this customer.");

            return Ok(new { success = true });
        }

        [HttpPost("customers/{userId:int}/unblock")]
        public async Task<IActionResult> UnblockCustomer(int userId)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());

            if (user == null || !await _userManager.IsInRoleAsync(user, AppRoles.Customer))
                return NotFound();

            user.Status = "Active";
            var result = await _userManager.UpdateAsync(user);

            if (!result.Succeeded)
                return Fail(StatusCodes.Status400BadRequest, "Could not unblock this customer.");

            return Ok(new { success = true });
        }

        // ---- Knowledge base ----------------------------------------------------------------

        [HttpGet("categories")]
        public async Task<IActionResult> Categories()
        {
            var categories = await _categories.GetAllAsync();
            return Ok(categories.OrderBy(c => c.Name).Select(c => new { c.CategoryId, c.Name, c.Description }));
        }

        public class CategoryRequest
        {
            [Required]
            [MaxLength(200)]
            public string Name { get; set; } = string.Empty;

            [MaxLength(1000)]
            public string? Description { get; set; }
        }

        [HttpPost("categories")]
        public async Task<IActionResult> CreateCategory([FromBody] CategoryRequest request)
        {
            var name = request.Name.Trim();
            var existing = await _categories.GetAllAsync();
            if (existing.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return Fail(StatusCodes.Status409Conflict, "A category with this name already exists.");
            }

            var category = new ArticleCategory { Name = name, Description = request.Description?.Trim() };
            _categories.Add(category);
            await _categories.SaveChangesAsync();

            return StatusCode(StatusCodes.Status201Created, new { category.CategoryId, category.Name, category.Description });
        }

        [HttpGet("articles")]
        public async Task<IActionResult> Articles()
        {
            var categories = (await _categories.GetAllAsync()).ToDictionary(c => c.CategoryId, c => c.Name);
            var articles = await _articles.GetAllAsync();

            return Ok(articles.OrderByDescending(a => a.UpdatedAt).Select(a => new
            {
                a.ArticleId,
                a.Title,
                a.Status,
                a.UpdatedAt,
                category = categories.TryGetValue(a.CategoryId, out var name) ? name : string.Empty
            }));
        }

        public class ArticleRequest
        {
            [Range(1, int.MaxValue)]
            public int CategoryId { get; set; }

            [Required]
            [MaxLength(200)]
            public string Title { get; set; } = string.Empty;

            [Required]
            public string Content { get; set; } = string.Empty;

            public string Status { get; set; } = "Draft";
        }

        [HttpPost("articles")]
        public async Task<IActionResult> CreateArticle([FromBody] ArticleRequest request)
        {
            if (!ArticleStatuses.Contains(request.Status))
            {
                return Fail(StatusCodes.Status400BadRequest, "Status must be Draft, Published or Archived.");
            }

            if (await _categories.GetByIdAsync(request.CategoryId) == null)
            {
                return Fail(StatusCodes.Status400BadRequest, "The selected category does not exist.");
            }

            var article = new KnowledgeArticle
            {
                CategoryId = request.CategoryId,
                CreatedBy = await GetAdminIdAsync(),
                Title = request.Title.Trim(),
                Content = request.Content.Trim(),
                Status = request.Status,
                UpdatedAt = DateTime.UtcNow
            };

            _articles.Add(article);
            await _articles.SaveChangesAsync();

            return StatusCode(StatusCodes.Status201Created, new { article.ArticleId, article.Title, article.Status });
        }

        public class StatusRequest
        {
            [Required]
            public string Status { get; set; } = string.Empty;
        }

        [HttpPost("articles/{articleId:int}/status")]
        public async Task<IActionResult> SetArticleStatus(int articleId, [FromBody] StatusRequest request)
        {
            if (!ArticleStatuses.Contains(request.Status))
            {
                return Fail(StatusCodes.Status400BadRequest, "Status must be Draft, Published or Archived.");
            }

            var article = await _articles.GetByIdAsync(articleId);
            if (article == null) return Fail(StatusCodes.Status404NotFound, "Article not found.");

            article.Status = request.Status;
            article.UpdatedAt = DateTime.UtcNow;
            _articles.Update(article);
            await _articles.SaveChangesAsync();

            return Ok(new { success = true });
        }

        // ---- AI configuration --------------------------------------------------------------

        [HttpGet("ai-configuration")]
        public async Task<IActionResult> AiConfiguration()
        {
            var config = await _aiConfigurations.GetActiveAsync();
            if (config == null) return Fail(StatusCodes.Status404NotFound, "No active AI configuration exists.");

            return Ok(new { config.VersionNumber, config.ModelName, config.MinConfidence, config.IsActive, config.CreatedAt });
        }

        public class AiConfigurationRequest
        {
            [Required]
            [MaxLength(200)]
            public string ModelName { get; set; } = string.Empty;

            [Range(0, 1)]
            public decimal MinConfidence { get; set; }
        }

        [HttpPost("ai-configuration")]
        public async Task<IActionResult> UpdateAiConfiguration([FromBody] AiConfigurationRequest request)
        {
            var config = await _aiConfigurations.GetActiveAsync();
            if (config == null) return Fail(StatusCodes.Status404NotFound, "No active AI configuration exists.");

            config.ModelName = request.ModelName.Trim();
            config.MinConfidence = Math.Round(request.MinConfidence, 2);
            _aiConfigurations.Update(config);
            await _aiConfigurations.SaveChangesAsync();

            return Ok(new { success = true });
        }

        // ---- Policies ----------------------------------------------------------------------

        [HttpGet("policies")]
        public async Task<IActionResult> Policies()
        {
            var policies = await _policies.GetAllAsync();
            return Ok(policies.OrderBy(p => p.PolicyName).Select(p => new { p.PolicyId, p.PolicyName, p.PolicyValue, p.UpdatedAt }));
        }

        public class PolicyRequest
        {
            [Required]
            [MaxLength(200)]
            public string PolicyName { get; set; } = string.Empty;

            [Required]
            public string PolicyValue { get; set; } = string.Empty;
        }

        // Creates the policy, or updates its value when the name already exists.
        [HttpPost("policies")]
        public async Task<IActionResult> SavePolicy([FromBody] PolicyRequest request)
        {
            var name = request.PolicyName.Trim();
            var adminId = await GetAdminIdAsync();
            var existing = (await _policies.GetAllAsync())
                .FirstOrDefault(p => string.Equals(p.PolicyName, name, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                _policies.Add(new SystemPolicy
                {
                    PolicyName = name,
                    PolicyValue = request.PolicyValue.Trim(),
                    UpdatedBy = adminId,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.PolicyValue = request.PolicyValue.Trim();
                existing.UpdatedBy = adminId;
                existing.UpdatedAt = DateTime.UtcNow;
                _policies.Update(existing);
            }

            await _policies.SaveChangesAsync();
            return Ok(new { success = true });
        }

        // ---- Activity log ------------------------------------------------------------------

        [HttpGet("activity")]
        public async Task<IActionResult> Activity()
        {
            var logs = await _logs.GetAllAsync();
            return Ok(logs.OrderByDescending(l => l.CreatedAt).Take(100)
                .Select(l => new { l.LogId, l.ActionType, l.Details, l.CreatedAt, l.UserId, l.ConversationId, l.TicketId }));
        }

        // ---- Refunds -----------------------------------------------------------------------

        [HttpGet("refunds")]
        public async Task<IActionResult> Refunds()
        {
            var refunds = new List<RefundRequestDto>();
            foreach (var status in RefundStates)
            {
                refunds.AddRange(await _refundService.GetRefundsByStatusAsync(status));
            }

            var orderNumbers = new Dictionary<int, string>();
            var rows = new List<object>();

            foreach (var refund in refunds.OrderByDescending(r => r.InitiatedAt))
            {
                if (!orderNumbers.TryGetValue(refund.OrderId, out var orderNumber))
                {
                    orderNumber = (await _orders.GetByIdAsync(refund.OrderId))?.OrderNumber ?? string.Empty;
                    orderNumbers[refund.OrderId] = orderNumber;
                }

                rows.Add(new
                {
                    refund.RefundId,
                    orderNumber,
                    refund.Amount,
                    refund.Reason,
                    refund.Status,
                    refund.InitiatedAt
                });
            }

            return Ok(rows);
        }

        // Allowed transitions (Pending -> Approved/Rejected, Approved -> Completed/Failed) are enforced by RefundService.
        [HttpPost("refunds/{refundId:int}/status")]
        public async Task<IActionResult> SetRefundStatus(int refundId, [FromBody] StatusRequest request)
        {
            var refund = await _refundService.ChangeStatusAsync(new ChangeRefundStatusDto
            {
                RefundId = refundId,
                NewStatus = request.Status
            });

            return Ok(new { success = true, refund });
        }
    }
}
