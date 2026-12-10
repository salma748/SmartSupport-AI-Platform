using System.Text.Json.Nodes;
using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.DTOs.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Orders;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.DAL.Entites;
using Xunit;
using static SmartSupport_AI.Tests.AIAgentListOrdersTests;

namespace SmartSupport_AI.Tests
{
    public class AIAgentCancelOrderTests
    {
        private const string OrderNumber = "BA-100007";

        [Fact]
        public async Task Cancel_order_cancels_a_pending_order_of_the_signed_in_customer()
        {
            var (response, cancelCalls, declared) = await RunCancelOrderAsync(OrderStatuses.Pending);

            Assert.Contains("cancel_order", declared);
            Assert.Equal(new[] { (OrderNumber, SignedInCustomerId) }, cancelCalls);
            Assert.Equal(OrderStatuses.Cancelled, response["status"]!.GetValue<string>());
            Assert.Null(response["error"]);
        }

        [Theory]
        [InlineData(OrderStatuses.Shipped, "already been shipped")]
        [InlineData(OrderStatuses.Delivered, "ask for a refund instead")]
        [InlineData(OrderStatuses.Cancelled, "already cancelled")]
        public async Task Cancel_order_refuses_orders_that_can_no_longer_be_cancelled(string status, string reason)
        {
            var (response, cancelCalls, _) = await RunCancelOrderAsync(status);

            Assert.Empty(cancelCalls);
            Assert.Equal(status, response["status"]!.GetValue<string>());
            Assert.Contains(reason, response["error"]!.GetValue<string>());
        }

        [Fact]
        public async Task Cancel_order_cannot_touch_another_customers_order()
        {
            // The order belongs to someone else, so the store lookup for the signed-in customer finds nothing.
            var (response, cancelCalls, _) = await RunCancelOrderAsync(OrderStatuses.Pending, ownerId: SignedInCustomerId + 1);

            Assert.Empty(cancelCalls);
            Assert.Contains("was not found", response["error"]!.GetValue<string>());
        }

        // Has Gemini call cancel_order once and returns what the tool sent back, the store's cancel calls,
        // and the names of the tools offered to Gemini.
        private static async Task<(JsonNode Response, List<(string, int)> CancelCalls, List<string> Declared)> RunCancelOrderAsync(
            string orderStatus, int ownerId = SignedInCustomerId)
        {
            var cancelCalls = new List<(string, int)>();
            var order = new Order { OrderId = 7, CustomerId = ownerId, OrderNumber = OrderNumber, OrderStatus = orderStatus };

            var store = Fake<IStoreService>.Create(new()
            {
                [nameof(IStoreService.GetCustomerOrderTrackingAsync)] = args =>
                    Task.FromResult<TrackingResult?>((string)args![0]! == OrderNumber && (int)args[1]! == ownerId
                        ? new TrackingResult { Order = order }
                        : null),
                [nameof(IStoreService.CancelOrderAsync)] = args =>
                {
                    cancelCalls.Add(((string)args![0]!, (int)args[1]!));
                    return Task.CompletedTask;
                }
            });

            var gemini = new ScriptedGemini(
                ModelTurn(new JsonObject { ["functionCall"] = new JsonObject { ["name"] = "cancel_order", ["args"] = new JsonObject { ["order_number"] = OrderNumber } } }),
                ModelTurn(new JsonObject { ["text"] = """{"answer": "Done.", "intent": "General", "confidence": 0.9, "escalate": false, "escalation_reason": "", "used_article_ids": []}""" }));

            var reply = await CreateAgent(gemini, Fake<IOrderService>.Create(), "Yes, please cancel " + OrderNumber, store)
                .ReplyAsync(ConversationId, SignedInCustomerId, TriggerMessageId);
            Assert.NotNull(reply);

            var declared = gemini.Requests[0]["tools"]![0]!["functionDeclarations"]!.AsArray()
                .Select(d => d!["name"]!.GetValue<string>())
                .ToList();

            var response = gemini.Requests[1]["contents"]!.AsArray()
                .SelectMany(c => c!["parts"]!.AsArray())
                .Select(p => p!["functionResponse"])
                .Single(r => r != null)!["response"]!;

            return (response, cancelCalls, declared);
        }
    }
}
