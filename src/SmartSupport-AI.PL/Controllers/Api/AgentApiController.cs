using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.DTOs.Tickets;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.Tickets;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;
using SmartSupport_AI.DAL.Repositories.Interfaces.Tickets;
using SmartSupport_AI.PL.Infrastructure;

namespace SmartSupport_AI.PL.Controllers.Api
{
    [Route("api/agent")]
    [Authorize(Roles = AppRoles.SupportAgent)]
    public class AgentApiController : ApiControllerBase
    {
        private static readonly string[] AllStatuses =
            { TicketStatuses.Open, TicketStatuses.InProgress, TicketStatuses.Resolved, TicketStatuses.Closed };

        private readonly ISupportAgentService _agentService;
        private readonly ITicketService _ticketService;
        private readonly ITicketAssignmentRepository _assignmentRepository;
        private readonly IGenericRepository<Conversation> _conversationRepository;
        private readonly IGenericRepository<Customer> _customerRepository;
        private readonly UserManager<User> _userManager;
        private readonly IMessageRepository _messageRepository;
        private readonly IMessageService _messageService;
        private readonly IInternalNoteService _noteService;

        public AgentApiController(
            ISupportAgentService agentService,
            ITicketService ticketService,
            ITicketAssignmentRepository assignmentRepository,
            IGenericRepository<Conversation> conversationRepository,
            IGenericRepository<Customer> customerRepository,
            UserManager<User> userManager,
            IMessageRepository messageRepository,
            IMessageService messageService,
            IInternalNoteService noteService)
        {
            _agentService = agentService;
            _ticketService = ticketService;
            _assignmentRepository = assignmentRepository;
            _conversationRepository = conversationRepository;
            _customerRepository = customerRepository;
            _userManager = userManager;
            _messageRepository = messageRepository;
            _messageService = messageService;
            _noteService = noteService;
        }

        [HttpGet("profile")]
        public async Task<IActionResult> Profile()
        {
            var agent = await _agentService.GetByUserIdAsync(CurrentUserId);
            if (agent == null) return Fail(StatusCodes.Status404NotFound, "Agent profile was not found.");
            return Ok(agent);
        }

        // All tickets with their customer name and current assignee. scope=mine limits to the signed-in agent.
        [HttpGet("tickets")]
        public async Task<IActionResult> Tickets([FromQuery] string? scope)
        {
            var agent = await _agentService.GetByUserIdAsync(CurrentUserId);
            if (agent == null) return Fail(StatusCodes.Status404NotFound, "Agent profile was not found.");

            var tickets = new List<TicketDto>();
            foreach (var status in AllStatuses)
            {
                tickets.AddRange(await _ticketService.GetTicketsByStatusAsync(status));
            }

            var customerNames = new Dictionary<int, string>();
            var rows = new List<object>();

            foreach (var ticket in tickets.OrderByDescending(t => t.CreatedAt))
            {
                var assignment = await _assignmentRepository.GetCurrentByTicketIdAsync(ticket.TicketId);
                var assignedToMe = assignment?.AgentId == agent.AgentId;

                if (string.Equals(scope, "mine", StringComparison.OrdinalIgnoreCase) && !assignedToMe) continue;

                var conversation = await _conversationRepository.GetByIdAsync(ticket.ConversationId);
                var customerName = "Unknown";
                if (conversation != null)
                {
                    if (!customerNames.TryGetValue(conversation.CustomerId, out customerName!))
                    {
                        var customer = await _customerRepository.GetByIdAsync(conversation.CustomerId);
                        var user = customer == null ? null : await _userManager.FindByIdAsync(customer.UserId.ToString());
                        customerName = user?.FullName ?? "Unknown";
                        customerNames[conversation.CustomerId] = customerName;
                    }
                }

                rows.Add(new
                {
                    ticket.TicketId,
                    ticket.ConversationId,
                    ticket.Priority,
                    ticket.Status,
                    ticket.EscalationReason,
                    ticket.ConvSummary,
                    ticket.CreatedAt,
                    customerName,
                    assignedAgentId = assignment?.AgentId,
                    assignedToMe
                });
            }

            return Ok(new { agentId = agent.AgentId, tickets = rows });
        }

        // Assigns an unassigned ticket to the signed-in agent and moves it Open -> In Progress.
        [HttpPost("tickets/{ticketId:int}/take")]
        public async Task<IActionResult> Take(int ticketId)
        {
            var agent = await _agentService.GetByUserIdAsync(CurrentUserId);
            if (agent == null) return Fail(StatusCodes.Status404NotFound, "Agent profile was not found.");

            var ticket = await _ticketService.GetTicketAsync(ticketId);
            if (ticket == null) return Fail(StatusCodes.Status404NotFound, "Ticket not found.");

            var current = await _assignmentRepository.GetCurrentByTicketIdAsync(ticketId);
            if (current != null && current.AgentId != agent.AgentId)
            {
                return Fail(StatusCodes.Status409Conflict, "This ticket is already assigned to another agent.");
            }

            if (current == null)
            {
                await _ticketService.AssignTicketAsync(new AssignTicketDto { TicketId = ticketId, AgentId = agent.AgentId });
            }

            if (ticket.Status == TicketStatuses.Open)
            {
                ticket = await _ticketService.ChangeStatusAsync(new ChangeTicketStatusDto
                {
                    TicketId = ticketId,
                    NewStatus = TicketStatuses.InProgress,
                    ChangedByUserId = CurrentUserId
                });
            }

            // The AI stays silent and the agent may reply only once the conversation is owned by the agent.
            await EnsureConversationOwnerAsync(ticket.ConversationId, agent.AgentId);

            return Ok(new { success = true, ticket });
        }

        private async Task EnsureConversationOwnerAsync(int conversationId, int agentId)
        {
            var conversation = await _conversationRepository.GetByIdAsync(conversationId);
            if (conversation != null && conversation.AgentId != agentId)
            {
                conversation.AgentId = agentId;
                _conversationRepository.Update(conversation);
                await _conversationRepository.SaveChangesAsync();
            }
        }

        public class ChangeStatusRequest
        {
            [System.ComponentModel.DataAnnotations.Required]
            public string NewStatus { get; set; } = string.Empty;
            public string? Reason { get; set; }
        }

        // Status rules (allowed transitions) are enforced by TicketService.
        [HttpPost("tickets/{ticketId:int}/status")]
        public async Task<IActionResult> ChangeStatus(int ticketId, [FromBody] ChangeStatusRequest request)
        {
            var agent = await _agentService.GetByUserIdAsync(CurrentUserId);
            if (agent == null) return Fail(StatusCodes.Status404NotFound, "Agent profile was not found.");

            var current = await _assignmentRepository.GetCurrentByTicketIdAsync(ticketId);
            if (current == null || current.AgentId != agent.AgentId)
            {
                return Fail(StatusCodes.Status403Forbidden, "Only the assigned agent can change this ticket.");
            }

            var ticket = await _ticketService.ChangeStatusAsync(new ChangeTicketStatusDto
            {
                TicketId = ticketId,
                NewStatus = request.NewStatus,
                ChangedByUserId = CurrentUserId,
                Reason = request.Reason
            });

            return Ok(new { success = true, ticket });
        }

        // ---- Conversation view and reply -------------------------------------------------

        [HttpGet("tickets/{ticketId:int}/messages")]
        public async Task<IActionResult> TicketMessages(int ticketId)
        {
            var ticket = await _ticketService.GetTicketAsync(ticketId);
            if (ticket == null) return Fail(StatusCodes.Status404NotFound, "Ticket not found.");

            var messages = await _messageRepository.GetByConversationIdAsync(ticket.ConversationId);

            return Ok(messages.OrderBy(m => m.SequenceNo).Select(m => new
            {
                m.MessageId,
                m.SenderType,
                m.Content,
                m.SentAt,
                m.SequenceNo
            }));
        }

        public class ReplyRequest
        {
            [System.ComponentModel.DataAnnotations.Required]
            [System.ComponentModel.DataAnnotations.MaxLength(4000)]
            public string Content { get; set; } = string.Empty;
        }

        [HttpPost("tickets/{ticketId:int}/reply")]
        public async Task<IActionResult> Reply(int ticketId, [FromBody] ReplyRequest request)
        {
            var agent = await _agentService.GetByUserIdAsync(CurrentUserId);
            if (agent == null) return Fail(StatusCodes.Status404NotFound, "Agent profile was not found.");

            var ticket = await _ticketService.GetTicketAsync(ticketId);
            if (ticket == null) return Fail(StatusCodes.Status404NotFound, "Ticket not found.");

            var current = await _assignmentRepository.GetCurrentByTicketIdAsync(ticketId);
            if (current == null || current.AgentId != agent.AgentId)
            {
                return Fail(StatusCodes.Status403Forbidden, "Only the assigned agent can reply to this customer.");
            }

            await EnsureConversationOwnerAsync(ticket.ConversationId, agent.AgentId);

            var message = await _messageService.SaveAgentMessageAsync(ticket.ConversationId, agent.AgentId, request.Content.Trim());
            if (message == null)
            {
                return Fail(StatusCodes.Status409Conflict, "The conversation is no longer active, so a reply cannot be sent.");
            }

            return Ok(new { success = true, message });
        }

        // ---- Internal notes (never exposed to customers) --------------------------------

        [HttpGet("tickets/{ticketId:int}/notes")]
        public async Task<IActionResult> Notes(int ticketId)
        {
            var notes = await _noteService.GetNotesByTicketAsync(ticketId);
            return Ok(notes.OrderBy(n => n.CreatedAt));
        }

        [HttpPost("tickets/{ticketId:int}/notes")]
        public async Task<IActionResult> AddNote(int ticketId, [FromBody] ReplyRequest request)
        {
            var agent = await _agentService.GetByUserIdAsync(CurrentUserId);
            if (agent == null) return Fail(StatusCodes.Status404NotFound, "Agent profile was not found.");

            var note = await _noteService.AddNoteAsync(new AddInternalNoteDto
            {
                TicketId = ticketId,
                AgentId = agent.AgentId,
                Content = request.Content.Trim()
            });

            return StatusCode(StatusCodes.Status201Created, note);
        }

        // ---- Customer lookup ---------------------------------------------------------------

        [HttpGet("customers")]
        public async Task<IActionResult> Customers([FromQuery] string? q)
        {
            var term = q?.Trim();
            var users = await _userManager.GetUsersInRoleAsync(AppRoles.Customer);

            var matches = users
                .Where(u => string.IsNullOrEmpty(term)
                    || u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (u.Email ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.FullName)
                .Take(25)
                .Select(u => new { u.Id, u.FullName, u.Email, u.PhoneNumber, u.CreatedAt });

            return Ok(matches);
        }
    }
}
