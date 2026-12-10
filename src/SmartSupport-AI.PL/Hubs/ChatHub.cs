using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SmartSupport_AI.BLL.DTOs.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.AI;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;

namespace SmartSupport_AI.PL.Hubs
{
    [Authorize(Roles = "Customer")]
    public class ChatHub : Hub
    {
        private readonly IConversationRepository _conversationRepository;
        private readonly IMessageService _messageService;
        private readonly IAIAgentService _aiAgentService;
        private readonly ICustomerService _customerService;

        public ChatHub(
            IConversationRepository conversationRepository,
            IMessageService messageService,
            IAIAgentService aiAgentService,
            ICustomerService customerService)
        {
            _conversationRepository = conversationRepository;
            _messageService = messageService;
            _aiAgentService = aiAgentService;
            _customerService = customerService;
        }

        // The customer id sent by the client is only checked, never trusted: it must belong to the signed-in user.
        private async Task VerifyCustomerAsync(int claimedCustomerId)
        {
            if (!int.TryParse(Context.UserIdentifier, out var userId))
            {
                throw new HubException("You are not signed in.");
            }

            var customer = await _customerService.GetByUserIdAsync(userId);

            if (customer == null || customer.CustomerId != claimedCustomerId)
            {
                throw new HubException("You are not authorized to act for this customer.");
            }
        }

        public async Task JoinConversation(int conversationId, int customerId)
        {
            await VerifyCustomerAsync(customerId);

            var conversation = await _conversationRepository.GetByIdAsync(conversationId);

            if (conversation == null || conversation.CustomerId != customerId)
            {
                throw new HubException("You are not authorized to join this conversation.");
            }

            var groupName = $"conversation_{conversationId}";

            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        }

        // Saves the customer's message, then lets the AI Agent reply. Both are sent to the conversation group.
        public async Task SendMessage(int conversationId, int customerId, string content)
        {
            await VerifyCustomerAsync(customerId);

            var message = await _messageService.SendMessageAsync(
                customerId,
                new SendMessageDto { ConversationId = conversationId, Content = content });

            if (message == null)
            {
                throw new HubException("You are not authorized to send messages to this conversation.");
            }

            var groupName = $"conversation_{conversationId}";

            await Clients.Group(groupName).SendAsync("ReceiveMessage", message);

            var reply = await _aiAgentService.ReplyAsync(conversationId, customerId, message.MessageId, Context.ConnectionAborted);

            if (reply != null)
            {
                await Clients.Group(groupName).SendAsync("ReceiveMessage", reply.Message);
            }
        }
    }
}
