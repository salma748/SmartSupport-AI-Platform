using System.Collections;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmartSupport_AI.BLL.DTOs.AI;
using SmartSupport_AI.BLL.DTOs.Conversations;
using SmartSupport_AI.BLL.DTOs.Orders;
using SmartSupport_AI.BLL.Services.Classes.AI;
using SmartSupport_AI.BLL.Services.Interfaces.AI;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.Orders;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Tickets;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;
using SmartSupport_AI.DAL.Repositories.Interfaces.KnowledgeBase;
using SmartSupport_AI.DAL.Repositories.Interfaces.Orders;
using Xunit;

namespace SmartSupport_AI.Tests
{
    public class AIAgentListOrdersTests
    {
        internal const int SignedInCustomerId = 7;
        internal const int ConversationId = 3;
        internal const int TriggerMessageId = 11;

        [Fact]
        public async Task List_my_orders_returns_only_the_signed_in_customers_newest_ten_orders()
        {
            var requestedCustomerIds = new List<int>();

            // 12 orders, oldest first, so the tool has to sort and cut them.
            var orders = Enumerable.Range(1, 12)
                .Select(i => new OrderDto
                {
                    OrderId = i,
                    CustomerId = SignedInCustomerId,
                    OrderNumber = $"BA-{i:000}",
                    OrderStatus = "Shipped",
                    TotalAmount = 100 * i,
                    PlacedAt = new DateTime(2026, 1, i, 0, 0, 0, DateTimeKind.Utc)
                })
                .ToList();

            var orderService = Fake<IOrderService>.Create(new()
            {
                [nameof(IOrderService.GetOrdersByCustomerAsync)] = args =>
                {
                    var customerId = (int)args![0]!;
                    requestedCustomerIds.Add(customerId);
                    return Task.FromResult(customerId == SignedInCustomerId ? orders : new List<OrderDto>());
                }
            });

            var gemini = new ScriptedGemini(
                ModelTurn(new JsonObject { ["functionCall"] = new JsonObject { ["name"] = "list_my_orders", ["args"] = new JsonObject() } }),
                ModelTurn(new JsonObject { ["text"] = """{"answer": "Which order do you mean?", "intent": "General", "confidence": 0.9, "escalate": false, "escalation_reason": "", "used_article_ids": []}""" }));

            var reply = await CreateAgent(gemini, orderService).ReplyAsync(ConversationId, SignedInCustomerId, TriggerMessageId);

            Assert.NotNull(reply);
            Assert.Equal(new[] { SignedInCustomerId }, requestedCustomerIds);

            // The tool is offered to Gemini.
            var declared = gemini.Requests[0]["tools"]![0]!["functionDeclarations"]!.AsArray()
                .Select(d => d!["name"]!.GetValue<string>());
            Assert.Contains("list_my_orders", declared);

            // What the tool sent back to Gemini in the second request.
            var toolResponse = gemini.Requests[1]["contents"]!.AsArray()
                .SelectMany(c => c!["parts"]!.AsArray())
                .Select(p => p!["functionResponse"])
                .Single(r => r != null)!;

            Assert.Equal("list_my_orders", toolResponse["name"]!.GetValue<string>());
            Assert.Equal(12, toolResponse["response"]!["total_orders"]!.GetValue<int>());
            Assert.Equal(12, toolResponse["response"]!["active_orders"]!.GetValue<int>());
            Assert.Equal(0, toolResponse["response"]!["closed_orders"]!.GetValue<int>());

            var listed = toolResponse["response"]!["orders"]!.AsArray()
                .Select(o => o!["order_number"]!.GetValue<string>())
                .ToList();

            Assert.Equal(10, listed.Count);
            Assert.Equal("BA-012", listed[0]);
            Assert.Equal("BA-003", listed[^1]);
        }

        [Fact]
        public async Task List_my_orders_hides_delivered_and_cancelled_orders_by_default()
        {
            var response = await RunListMyOrdersAsync(MixedOrders(), new JsonObject());

            Assert.Equal(new[] { "BA-004", "BA-001" }, ListedNumbers(response));
            Assert.Equal(4, response["total_orders"]!.GetValue<int>());
            Assert.Equal(2, response["active_orders"]!.GetValue<int>());
            Assert.Equal(2, response["closed_orders"]!.GetValue<int>());
            Assert.False(response["includes_closed"]!.GetValue<bool>());
        }

        [Fact]
        public async Task List_my_orders_includes_delivered_and_cancelled_orders_when_asked()
        {
            var response = await RunListMyOrdersAsync(MixedOrders(), new JsonObject { ["include_closed"] = true });

            Assert.Equal(new[] { "BA-004", "BA-003", "BA-002", "BA-001" }, ListedNumbers(response));
            Assert.Equal(2, response["closed_orders"]!.GetValue<int>());
            Assert.True(response["includes_closed"]!.GetValue<bool>());
        }

        [Theory]
        [InlineData("I want to cancel my order", "NOT written in Arabic script")]
        [InlineData("عايز ألغي الأوردر", "written in Arabic script, so reply in Arabic")]
        public async Task System_prompt_pins_the_reply_language_to_the_customers_message(string customerText, string expected)
        {
            var gemini = new ScriptedGemini(
                ModelTurn(new JsonObject { ["text"] = """{"answer": "OK", "intent": "General", "confidence": 0.9, "escalate": false, "escalation_reason": "", "used_article_ids": []}""" }));

            await CreateAgent(gemini, Fake<IOrderService>.Create(), customerText).ReplyAsync(ConversationId, SignedInCustomerId, TriggerMessageId);

            var systemPrompt = gemini.Requests[0]["systemInstruction"]!["parts"]![0]!["text"]!.GetValue<string>();
            Assert.Contains(expected, systemPrompt);
        }

        private static List<OrderDto> MixedOrders()
        {
            var statuses = new[] { "Pending", "Delivered", "Cancelled", "Out for Delivery" };
            return statuses
                .Select((status, i) => new OrderDto
                {
                    OrderId = i + 1,
                    CustomerId = SignedInCustomerId,
                    OrderNumber = $"BA-{i + 1:000}",
                    OrderStatus = status,
                    TotalAmount = 100,
                    PlacedAt = new DateTime(2026, 1, i + 1, 0, 0, 0, DateTimeKind.Utc)
                })
                .ToList();
        }

        private static List<string> ListedNumbers(JsonNode response) =>
            response["orders"]!.AsArray().Select(o => o!["order_number"]!.GetValue<string>()).ToList();

        // Has Gemini call list_my_orders once with the given args and returns what the tool sent back.
        private static async Task<JsonNode> RunListMyOrdersAsync(List<OrderDto> orders, JsonObject toolArgs)
        {
            var orderService = Fake<IOrderService>.Create(new()
            {
                [nameof(IOrderService.GetOrdersByCustomerAsync)] = _ => Task.FromResult(orders)
            });

            var gemini = new ScriptedGemini(
                ModelTurn(new JsonObject { ["functionCall"] = new JsonObject { ["name"] = "list_my_orders", ["args"] = toolArgs } }),
                ModelTurn(new JsonObject { ["text"] = """{"answer": "Here are your orders.", "intent": "General", "confidence": 0.9, "escalate": false, "escalation_reason": "", "used_article_ids": []}""" }));

            var reply = await CreateAgent(gemini, orderService).ReplyAsync(ConversationId, SignedInCustomerId, TriggerMessageId);
            Assert.NotNull(reply);

            return gemini.Requests[1]["contents"]!.AsArray()
                .SelectMany(c => c!["parts"]!.AsArray())
                .Select(p => p!["functionResponse"])
                .Single(r => r != null)!["response"]!;
        }

        internal static JsonObject ModelTurn(JsonObject part) => new()
        {
            ["candidates"] = new JsonArray(new JsonObject
            {
                ["content"] = new JsonObject { ["role"] = "model", ["parts"] = new JsonArray(part) }
            })
        };

        internal static AIAgentService CreateAgent(IGeminiClient gemini, IOrderService orderService, string customerText = "Where is my order?", IStoreService? storeService = null)
        {
            var conversations = Fake<IConversationRepository>.Create(new()
            {
                ["GetByIdAsync"] = _ => Task.FromResult<Conversation?>(new Conversation
                {
                    ConversationId = ConversationId,
                    CustomerId = SignedInCustomerId,
                    ConfigId = 1,
                    Status = "Active"
                })
            });

            var configurations = Fake<IAIConfigurationRepository>.Create(new()
            {
                ["GetByIdAsync"] = _ => Task.FromResult<AIConfiguration?>(new AIConfiguration
                {
                    ConfigId = 1,
                    ModelName = "test-model",
                    MinConfidence = 0.5m,
                    IsActive = true
                })
            });

            var messages = Fake<IMessageService>.Create(new()
            {
                [nameof(IMessageService.GetRecentMessagesAsync)] = _ => Task.FromResult<List<MessageDto>?>(new List<MessageDto>
                {
                    new() { MessageId = TriggerMessageId, ConversationId = ConversationId, SequenceNo = 1, SenderType = "Customer", Content = customerText }
                }),
                [nameof(IMessageService.SaveAIMessageAsync)] = args => Task.FromResult<MessageDto?>(new MessageDto
                {
                    MessageId = TriggerMessageId + 1,
                    ConversationId = ConversationId,
                    SequenceNo = 2,
                    SenderType = "AI",
                    Content = (string)args![1]!
                })
            });

            return new AIAgentService(
                gemini,
                Options.Create(new GeminiOptions { ApiKey = "test-key" }),
                NullLogger<AIAgentService>.Instance,
                conversations,
                configurations,
                Fake<IIntentRepository>.Create(),
                Fake<IKnowledgeArticleRepository>.Create(),
                Fake<ISystemPolicyRepository>.Create(),
                Fake<IAIResponseRepository>.Create(),
                Fake<IResponseArticleRepository>.Create(),
                Fake<IToolExecutionRepository>.Create(),
                Fake<IOrderStatusCheckRepository>.Create(),
                Fake<IRefundRequestRepository>.Create(),
                messages,
                orderService,
                Fake<IRefundService>.Create(),
                Fake<ITicketService>.Create(),
                storeService ?? Fake<IStoreService>.Create());
        }

        internal sealed class ScriptedGemini : IGeminiClient
        {
            private readonly Queue<JsonObject> _replies;
            public List<JsonObject> Requests { get; } = new();

            public ScriptedGemini(params JsonObject[] replies) => _replies = new Queue<JsonObject>(replies);

            public Task<JsonObject> GenerateContentAsync(string model, JsonObject request, CancellationToken cancellationToken = default)
            {
                // The agent keeps adding to the same request object, so keep a snapshot of each call.
                Requests.Add(request.DeepClone().AsObject());
                return Task.FromResult(_replies.Dequeue());
            }
        }

        // A stand-in for any interface: methods named in the handlers run them, every other method
        // returns an empty value (completed task, empty list, null) so the agent's bookkeeping calls just work.
        public class Fake<T> : DispatchProxy where T : class
        {
            private Dictionary<string, Func<object?[]?, object?>> _handlers = new();

            public static T Create(Dictionary<string, Func<object?[]?, object?>>? handlers = null)
            {
                var proxy = DispatchProxy.Create<T, Fake<T>>();
                ((Fake<T>)(object)proxy)._handlers = handlers ?? new();
                return proxy;
            }

            protected override object? Invoke(MethodInfo? method, object?[]? args)
            {
                if (_handlers.TryGetValue(method!.Name, out var handler))
                {
                    return handler(args);
                }

                return EmptyValue(method.ReturnType);
            }

            private static object? EmptyValue(Type type)
            {
                if (type == typeof(void)) return null;
                if (type == typeof(Task)) return Task.CompletedTask;

                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
                {
                    var inner = type.GetGenericArguments()[0];
                    return typeof(Task).GetMethod(nameof(Task.FromResult))!
                        .MakeGenericMethod(inner)
                        .Invoke(null, new[] { EmptyValue(inner) });
                }

                if (type.IsValueType) return Activator.CreateInstance(type);

                if (type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type))
                {
                    var list = Activator.CreateInstance(typeof(List<>).MakeGenericType(type.GetGenericArguments()[0]));
                    return type.IsInstanceOfType(list) ? list : null;
                }

                return null;
            }
        }
    }
}
