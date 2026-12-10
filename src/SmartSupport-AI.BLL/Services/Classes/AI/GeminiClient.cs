using Microsoft.Extensions.Options;
using SmartSupport_AI.BLL.DTOs.AI;
using SmartSupport_AI.BLL.Services.Interfaces.AI;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace SmartSupport_AI.BLL.Services.Classes.AI
{
    public class GeminiClient : IGeminiClient
    {
        private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/";

        // Waits before retry 1, 2 and 3 when Gemini is temporarily overloaded.
        private static readonly TimeSpan[] RetryDelays =
        {
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(6)
        };

        private readonly HttpClient _httpClient;
        private readonly GeminiOptions _options;

        public GeminiClient(HttpClient httpClient, IOptions<GeminiOptions> options)
        {
            _httpClient = httpClient;
            _options = options.Value;
        }

        public async Task<JsonObject> GenerateContentAsync(string model, JsonObject request, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                throw new InvalidOperationException("The Gemini API key is not configured (Gemini:ApiKey).");
            }

            var url = $"{BaseUrl}{Uri.EscapeDataString(model)}:generateContent";

            for (var attempt = 0; ; attempt++)
            {
                // A new request message is needed for every attempt (one cannot be sent twice).
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = JsonContent.Create(request)
                };

                // Sent as a header, not in the URL, so the key does not end up in logs.
                httpRequest.Headers.Add("x-goog-api-key", _options.ApiKey);

                using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return JsonNode.Parse(body)?.AsObject()
                        ?? throw new HttpRequestException("Gemini returned an empty response.");
                }

                if (IsTransient(response.StatusCode) && attempt < RetryDelays.Length)
                {
                    await Task.Delay(RetryDelays[attempt], cancellationToken);
                    continue;
                }

                throw new HttpRequestException(
                    $"Gemini request failed ({(int)response.StatusCode}): {body}", null, response.StatusCode);
            }
        }

        private static bool IsTransient(HttpStatusCode status) =>
            status is HttpStatusCode.TooManyRequests
                or HttpStatusCode.InternalServerError
                or HttpStatusCode.BadGateway
                or HttpStatusCode.ServiceUnavailable
                or HttpStatusCode.GatewayTimeout;
    }
}
