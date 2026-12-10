namespace SmartSupport_AI.BLL.DTOs.AI
{
    // Bound from the "Gemini" configuration section (see Program.cs).
    public class GeminiOptions
    {
        public string ApiKey { get; set; } = string.Empty;

        // Used when the active AIConfiguration has no ModelName.
        public string DefaultModel { get; set; } = "gemini-3.5-flash-lite";
    }
}
