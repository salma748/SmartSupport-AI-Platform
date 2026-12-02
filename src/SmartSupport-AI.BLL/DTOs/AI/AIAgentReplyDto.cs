using SmartSupport_AI.BLL.DTOs.Conversations;

namespace SmartSupport_AI.BLL.DTOs.AI
{
    public class AIAgentReplyDto
    {
        public MessageDto Message { get; set; } = null!;

        public int ResponseId { get; set; }

        public string Intent { get; set; } = string.Empty;

        public decimal Confidence { get; set; }

        public bool Escalated { get; set; }

        public int? TicketId { get; set; }
    }
}
