using SmartSupport_AI.BLL.DTOs.AI;

namespace SmartSupport_AI.BLL.Services.Interfaces.AI
{
    public interface IAIAgentService
    {
        // Generates, saves and returns the AI reply to a customer message that was already saved.
        // Returns null when the conversation is not the customer's, or a human agent has taken it over.
        Task<AIAgentReplyDto?> ReplyAsync(int conversationId, int customerId, int triggerMessageId, CancellationToken cancellationToken = default);
    }
}
