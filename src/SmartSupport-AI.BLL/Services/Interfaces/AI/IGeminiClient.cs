using System.Text.Json.Nodes;

namespace SmartSupport_AI.BLL.Services.Interfaces.AI
{
    // Thin wrapper over the Gemini "generateContent" REST endpoint.
    public interface IGeminiClient
    {
        Task<JsonObject> GenerateContentAsync(string model, JsonObject request, CancellationToken cancellationToken = default);
    }
}
