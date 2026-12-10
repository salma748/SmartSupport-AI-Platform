using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using SmartSupport_AI.BLL.DTOs.AI;
using SmartSupport_AI.BLL.Services.Classes.AI;
using Xunit;

namespace SmartSupport_AI.Tests
{
    public class GeminiClientTests
    {
        private sealed class SequenceHandler : HttpMessageHandler
        {
            private readonly Queue<HttpStatusCode> _responses;
            public int Calls { get; private set; }

            public SequenceHandler(params HttpStatusCode[] responses)
            {
                _responses = new Queue<HttpStatusCode>(responses);
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Calls++;
                var status = _responses.Dequeue();
                return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{}") });
            }
        }

        private static GeminiClient Create(HttpMessageHandler handler, string apiKey = "test-key") =>
            new(new HttpClient(handler), Options.Create(new GeminiOptions { ApiKey = apiKey }));

        [Fact]
        public async Task Retries_a_temporary_503_and_then_succeeds()
        {
            var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);

            var result = await Create(handler).GenerateContentAsync("model", new JsonObject());

            Assert.NotNull(result);
            Assert.Equal(2, handler.Calls);
        }

        [Fact]
        public async Task Does_not_retry_a_permanent_error()
        {
            var handler = new SequenceHandler(HttpStatusCode.NotFound);

            await Assert.ThrowsAsync<HttpRequestException>(() =>
                Create(handler).GenerateContentAsync("model", new JsonObject()));

            Assert.Equal(1, handler.Calls);
        }

        [Fact]
        public async Task Throws_when_no_api_key_is_configured()
        {
            var handler = new SequenceHandler();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Create(handler, apiKey: "").GenerateContentAsync("model", new JsonObject()));

            Assert.Equal(0, handler.Calls);
        }
    }
}
