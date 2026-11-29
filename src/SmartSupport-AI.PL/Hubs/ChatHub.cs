using Microsoft.AspNetCore.SignalR;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;

namespace SmartSupport_AI.PL.Hubs
{
    public class ChatHub : Hub
    {
        private readonly IConversationRepository _conversationRepository;

        public ChatHub(IConversationRepository conversationRepository)
        {
            _conversationRepository = conversationRepository;
        }

        public async Task JoinConversation(int conversationId, int customerId)
        {
            var conversation = await _conversationRepository.GetByIdAsync(conversationId);

            if (conversation == null || conversation.CustomerId != customerId)
            {
                throw new HubException("You are not authorized to join this conversation.");
            }

            var groupName = $"conversation_{conversationId}";

            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        }
    }
}
