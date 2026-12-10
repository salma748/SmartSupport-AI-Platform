using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.DTOs.AI;
using SmartSupport_AI.BLL.DTOs.Conversations;
using SmartSupport_AI.BLL.DTOs.Orders;
using SmartSupport_AI.BLL.DTOs.Tickets;
using SmartSupport_AI.BLL.Services.Interfaces.AI;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.Orders;
using SmartSupport_AI.BLL.Services.Interfaces.Store;
using SmartSupport_AI.BLL.Services.Interfaces.Tickets;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;
using SmartSupport_AI.DAL.Repositories.Interfaces.KnowledgeBase;
using SmartSupport_AI.DAL.Repositories.Interfaces.Orders;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SmartSupport_AI.BLL.Services.Classes.AI
{
    // The AI Agent: reads the conversation, retrieves knowledge articles, lets Gemini call
    // the order/refund tools, decides whether to escalate, and records everything it did
    // in AIResponse, ResponseArticle and ToolExecution.
    public class AIAgentService : IAIAgentService
    {
        private const int HistoryLength = 20;
        private const int MaxToolRounds = 5;
        private const int MaxArticles = 3;
        private const int MaxListedOrders = 10;
        private const string PublishedStatus = "Published";
        private const string FallbackIntentName = "General";

        private const string HandoffReply =
            "I'm not fully sure how to help with this, so I've passed your conversation to a human support agent. They will reply here shortly.";

        private const string UnavailableReply =
            "Sorry, I'm having trouble answering right now. I've passed your conversation to a human support agent, who will reply here shortly.";

        private static readonly HashSet<string> _stopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "you", "your", "with", "this", "that", "have", "what",
            "how", "can", "are", "was", "not", "but", "please", "want", "would", "from"
        };

        private readonly IGeminiClient _geminiClient;
        private readonly GeminiOptions _options;
        private readonly ILogger<AIAgentService> _logger;

        private readonly IConversationRepository _conversationRepository;
        private readonly IAIConfigurationRepository _configurationRepository;
        private readonly IIntentRepository _intentRepository;
        private readonly IKnowledgeArticleRepository _articleRepository;
        private readonly ISystemPolicyRepository _policyRepository;
        private readonly IAIResponseRepository _responseRepository;
        private readonly IResponseArticleRepository _responseArticleRepository;
        private readonly IToolExecutionRepository _toolExecutionRepository;
        private readonly IOrderStatusCheckRepository _orderStatusCheckRepository;
        private readonly IRefundRequestRepository _refundRequestRepository;

        private readonly IMessageService _messageService;
        private readonly IOrderService _orderService;
        private readonly IRefundService _refundService;
        private readonly ITicketService _ticketService;
        private readonly IStoreService _storeService;

        public AIAgentService(
            IGeminiClient geminiClient,
            IOptions<GeminiOptions> options,
            ILogger<AIAgentService> logger,
            IConversationRepository conversationRepository,
            IAIConfigurationRepository configurationRepository,
            IIntentRepository intentRepository,
            IKnowledgeArticleRepository articleRepository,
            ISystemPolicyRepository policyRepository,
            IAIResponseRepository responseRepository,
            IResponseArticleRepository responseArticleRepository,
            IToolExecutionRepository toolExecutionRepository,
            IOrderStatusCheckRepository orderStatusCheckRepository,
            IRefundRequestRepository refundRequestRepository,
            IMessageService messageService,
            IOrderService orderService,
            IRefundService refundService,
            ITicketService ticketService,
            IStoreService storeService)
        {
            _geminiClient = geminiClient;
            _options = options.Value;
            _logger = logger;
            _conversationRepository = conversationRepository;
            _configurationRepository = configurationRepository;
            _intentRepository = intentRepository;
            _articleRepository = articleRepository;
            _policyRepository = policyRepository;
            _responseRepository = responseRepository;
            _responseArticleRepository = responseArticleRepository;
            _toolExecutionRepository = toolExecutionRepository;
            _orderStatusCheckRepository = orderStatusCheckRepository;
            _refundRequestRepository = refundRequestRepository;
            _messageService = messageService;
            _orderService = orderService;
            _refundService = refundService;
            _ticketService = ticketService;
            _storeService = storeService;
        }

        public async Task<AIAgentReplyDto?> ReplyAsync(int conversationId, int customerId, int triggerMessageId, CancellationToken cancellationToken = default)
        {
            var conversation = await _conversationRepository.GetByIdAsync(conversationId);

            // The AI stays silent once a human agent owns the conversation.
            if (conversation == null
                || conversation.CustomerId != customerId
                || conversation.AgentId != null
                || conversation.Status != "Active")
            {
                return null;
            }

            var configuration = await _configurationRepository.GetByIdAsync(conversation.ConfigId)
                ?? throw new InvalidOperationException($"AI configuration {conversation.ConfigId} was not found.");

            var model = string.IsNullOrWhiteSpace(configuration.ModelName)
                ? _options.DefaultModel
                : configuration.ModelName;

            var history = await _messageService.GetRecentMessagesAsync(conversationId, customerId, HistoryLength)
                ?? new List<MessageDto>();

            var trigger = history.FirstOrDefault(m => m.MessageId == triggerMessageId && m.SenderType == "Customer")
                ?? throw new ArgumentException($"Customer message {triggerMessageId} was not found in conversation {conversationId}.");

            var intents = await _intentRepository.GetAllAsync();
            var policies = await _policyRepository.GetAllAsync();
            var articles = await RetrieveArticlesAsync(trigger.Content);

            var systemPrompt = BuildSystemPrompt(intents, policies, articles, trigger.Content);
            var toolCalls = new List<ToolCallRecord>();

            AgentDecision decision;

            try
            {
                decision = await RunAgentLoopAsync(model, systemPrompt, history, conversationId, customerId, toolCalls, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException
                                          or JsonException
                                          or InvalidOperationException
                                          or TaskCanceledException { CancellationToken.IsCancellationRequested: false })
            {
                _logger.LogError(ex, "AI agent failed for conversation {ConversationId}; escalating to a human.", conversationId);

                decision = new AgentDecision
                {
                    Answer = UnavailableReply,
                    Confidence = 0,
                    Escalate = true,
                    EscalationReason = "AI assistant unavailable"
                };
            }

            // Low confidence: do not send an answer the AI is unsure about; hand off instead.
            if (!decision.Escalate && decision.Confidence < configuration.MinConfidence)
            {
                decision.Answer = HandoffReply;
                decision.Escalate = true;
                decision.EscalationReason = $"AI confidence {decision.Confidence:0.00} is below the minimum {configuration.MinConfidence:0.00}";
            }

            int? ticketId = null;

            if (decision.Escalate)
            {
                ticketId = await EscalateAsync(conversation, decision.EscalationReason);
            }

            var aiMessage = await _messageService.SaveAIMessageAsync(conversationId, decision.Answer)
                ?? throw new InvalidOperationException($"Conversation {conversationId} was not found.");

            var intent = await ResolveIntentAsync(decision.Intent, intents);

            var response = new AIResponse
            {
                MessageId = aiMessage.MessageId,
                TriggerMsgId = trigger.MessageId,
                IntentId = intent.IntentId,
                ConfigId = configuration.ConfigId,
                Confidence = decision.Confidence,
                Escalated = decision.Escalate,
                CreatedAt = DateTime.UtcNow
            };

            _responseRepository.Add(response);
            await _responseRepository.SaveChangesAsync();

            await SaveEvidenceAsync(response.ResponseId, articles, decision.UsedArticleIds, toolCalls);

            return new AIAgentReplyDto
            {
                Message = aiMessage,
                ResponseId = response.ResponseId,
                Intent = intent.Name,
                Confidence = decision.Confidence,
                Escalated = decision.Escalate,
                TicketId = ticketId
            };
        }

        // ---------------------------------------------------------------- Gemini loop

        private async Task<AgentDecision> RunAgentLoopAsync(
            string model,
            string systemPrompt,
            List<MessageDto> history,
            int conversationId,
            int customerId,
            List<ToolCallRecord> toolCalls,
            CancellationToken cancellationToken)
        {
            var contents = BuildContents(history);

            var request = new JsonObject
            {
                ["systemInstruction"] = new JsonObject
                {
                    ["parts"] = new JsonArray(new JsonObject { ["text"] = systemPrompt })
                },
                ["contents"] = contents,
                ["tools"] = BuildToolDeclarations(),
                ["generationConfig"] = new JsonObject { ["temperature"] = 0.2 }
            };

            for (var round = 0; round <= MaxToolRounds; round++)
            {
                var result = await _geminiClient.GenerateContentAsync(model, request, cancellationToken);

                var content = result["candidates"]?[0]?["content"] as JsonObject
                    ?? throw new InvalidOperationException("Gemini returned no answer (the reply may have been blocked).");

                var parts = content["parts"] as JsonArray ?? new JsonArray();

                var functionCalls = parts
                    .Select(part => part?["functionCall"] as JsonObject)
                    .OfType<JsonObject>()
                    .ToList();

                if (functionCalls.Count == 0)
                {
                    var text = string.Concat(parts
                        .Where(part => part?["thought"]?.GetValue<bool>() != true)
                        .Select(part => part?["text"]?.GetValue<string>() ?? string.Empty));

                    return ParseDecision(text);
                }

                // Echo the model turn back unchanged (it may carry thought signatures Gemini requires).
                contents.Add(content.DeepClone());

                var responseParts = new JsonArray();

                foreach (var call in functionCalls)
                {
                    var name = call["name"]?.GetValue<string>() ?? string.Empty;
                    var args = call["args"] as JsonObject ?? new JsonObject();

                    var toolResult = await ExecuteToolAsync(name, args, conversationId, customerId, toolCalls);

                    var functionResponse = new JsonObject
                    {
                        ["name"] = name,
                        ["response"] = toolResult
                    };

                    if (call["id"] is JsonNode id)
                    {
                        functionResponse["id"] = id.DeepClone();
                    }

                    responseParts.Add(new JsonObject { ["functionResponse"] = functionResponse });
                }

                contents.Add(new JsonObject { ["role"] = "user", ["parts"] = responseParts });
            }

            throw new InvalidOperationException($"The AI agent exceeded {MaxToolRounds} tool rounds.");
        }

        private static JsonArray BuildContents(List<MessageDto> history)
        {
            var contents = new JsonArray();
            string? lastRole = null;
            var buffer = new StringBuilder();

            void Flush()
            {
                if (lastRole != null && buffer.Length > 0)
                {
                    contents.Add(new JsonObject
                    {
                        ["role"] = lastRole,
                        ["parts"] = new JsonArray(new JsonObject { ["text"] = buffer.ToString() })
                    });
                }

                buffer.Clear();
            }

            foreach (var message in history.OrderBy(m => m.SequenceNo))
            {
                var role = message.SenderType == "Customer" ? "user" : "model";

                // A conversation sent to Gemini must start with the customer.
                if (lastRole == null && role == "model")
                {
                    continue;
                }

                var text = message.SenderType == "Agent"
                    ? $"(Human support agent) {message.Content}"
                    : message.Content;

                if (role != lastRole)
                {
                    Flush();
                    lastRole = role;
                }
                else
                {
                    buffer.Append("\n\n");
                }

                buffer.Append(text);
            }

            Flush();

            return contents;
        }

        private static JsonArray BuildToolDeclarations()
        {
            return (JsonArray)JsonNode.Parse("""
                [
                  {
                    "functionDeclarations": [
                      {
                        "name": "list_my_orders",
                        "description": "List the customer's own most recent orders (newest first) with their order number, status, total and date. Use it when the customer asks about an order without giving an order number. By default only active orders are listed; Delivered, Cancelled and Refunded orders are left out and only counted in closed_orders.",
                        "parameters": {
                          "type": "object",
                          "properties": {
                            "include_closed": { "type": "boolean", "description": "Set to true only when the customer asks about past, delivered, received, cancelled or refunded orders, or wants a refund. Leave it out otherwise." }
                          }
                        }
                      },
                      {
                        "name": "check_order_status",
                        "description": "Look up the current status of one of the customer's own orders.",
                        "parameters": {
                          "type": "object",
                          "properties": {
                            "order_number": { "type": "string", "description": "The order number given by the customer." }
                          },
                          "required": ["order_number"]
                        }
                      },
                      {
                        "name": "request_refund",
                        "description": "Submit a refund request for one of the customer's delivered orders. Only call this after the customer has explicitly confirmed the order number, the amount and the reason.",
                        "parameters": {
                          "type": "object",
                          "properties": {
                            "order_number": { "type": "string", "description": "The order number." },
                            "amount": { "type": "number", "description": "The amount to refund." },
                            "reason": { "type": "string", "description": "Why the customer wants a refund." }
                          },
                          "required": ["order_number", "amount", "reason"]
                        }
                      },
                      {
                        "name": "cancel_order",
                        "description": "Cancel one of the customer's own orders. Only Pending or Processing orders can be cancelled. Only call this after the customer has explicitly confirmed the order number they want to cancel.",
                        "parameters": {
                          "type": "object",
                          "properties": {
                            "order_number": { "type": "string", "description": "The order number to cancel." }
                          },
                          "required": ["order_number"]
                        }
                      }
                    ]
                  }
                ]
                """)!;
        }

        // ---------------------------------------------------------------- Tools

        private static string CannotCancelReason(string status) => status switch
        {
            OrderStatuses.Shipped or OrderStatuses.OutForDelivery =>
                "This order has already been shipped, so it can no longer be cancelled. Once it is delivered the customer can ask for a refund.",
            OrderStatuses.Delivered =>
                "This order was already delivered, so it cannot be cancelled. The customer can ask for a refund instead.",
            OrderStatuses.Cancelled => "This order is already cancelled.",
            OrderStatuses.Refunded => "A refund was already approved for this order, so it cannot be cancelled.",
            _ => $"An order with status '{status}' cannot be cancelled."
        };

        // Delivered (received), cancelled and refunded orders are hidden from list_my_orders unless asked for.
        private static bool IsClosedOrder(string? status) =>
            string.Equals(status, OrderStatuses.Delivered, StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, OrderStatuses.Cancelled, StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, OrderStatuses.Refunded, StringComparison.OrdinalIgnoreCase);

        private async Task<JsonObject> ExecuteToolAsync(
            string name,
            JsonObject args,
            int conversationId,
            int customerId,
            List<ToolCallRecord> toolCalls)
        {
            JsonObject result;
            var status = "Succeeded";
            int? checkId = null;
            int? refundId = null;

            try
            {
                switch (name)
                {
                    case "list_my_orders":
                    {
                        // customerId is the signed-in customer: the model cannot ask for anyone else's orders.
                        var orders = await _orderService.GetOrdersByCustomerAsync(customerId);
                        var includeClosed = args["include_closed"] is JsonValue flag
                                            && flag.TryGetValue<bool>(out var include) && include;

                        var activeCount = orders.Count(o => !IsClosedOrder(o.OrderStatus));
                        var listable = includeClosed ? orders : orders.Where(o => !IsClosedOrder(o.OrderStatus));

                        var recent = new JsonArray();
                        foreach (var order in listable.OrderByDescending(o => o.PlacedAt).Take(MaxListedOrders))
                        {
                            recent.Add(new JsonObject
                            {
                                ["order_number"] = order.OrderNumber,
                                ["status"] = order.OrderStatus,
                                ["total"] = order.TotalAmount,
                                ["placed_at"] = order.PlacedAt
                            });
                        }

                        result = new JsonObject
                        {
                            ["total_orders"] = orders.Count,
                            ["active_orders"] = activeCount,
                            ["closed_orders"] = orders.Count - activeCount,
                            ["includes_closed"] = includeClosed,
                            ["orders"] = recent
                        };
                        break;
                    }

                    case "check_order_status":
                    {
                        var check = await _orderService.CheckOrderStatusAsync(new CheckOrderStatusDto
                        {
                            OrderNumber = GetString(args, "order_number"),
                            CustomerId = customerId,
                            ConversationId = conversationId
                        });

                        checkId = check.CheckId;
                        result = new JsonObject
                        {
                            ["status"] = check.StatusReturned,
                            ["checked_at"] = check.CheckedAt,
                            ["tracking"] = check.TrackingSummary
                        };
                        break;
                    }

                    case "request_refund":
                    {
                        var refund = await _refundService.RequestRefundAsync(new CreateRefundRequestDto
                        {
                            OrderNumber = GetString(args, "order_number"),
                            Amount = GetDecimal(args, "amount"),
                            Reason = GetString(args, "reason"),
                            CustomerId = customerId,
                            ConversationId = conversationId
                        });

                        refundId = refund.RefundId;
                        result = new JsonObject
                        {
                            ["refund_id"] = refund.RefundId,
                            ["amount"] = refund.Amount,
                            ["status"] = refund.Status
                        };
                        break;
                    }

                    case "cancel_order":
                    {
                        var orderNumber = GetString(args, "order_number");

                        // Same lookup as the store's Cancel button: only the signed-in customer's own order.
                        var tracking = await _storeService.GetCustomerOrderTrackingAsync(orderNumber, customerId)
                            ?? throw new KeyNotFoundException($"Order {orderNumber} was not found on this customer's account.");

                        var current = tracking.Order.OrderStatus;
                        if (current != OrderStatuses.Pending && current != OrderStatuses.Processing)
                        {
                            status = "Failed";
                            result = new JsonObject
                            {
                                ["order_number"] = tracking.Order.OrderNumber,
                                ["status"] = current,
                                ["error"] = CannotCancelReason(current)
                            };
                            break;
                        }

                        await _storeService.CancelOrderAsync(orderNumber, customerId);

                        result = new JsonObject
                        {
                            ["order_number"] = tracking.Order.OrderNumber,
                            ["status"] = OrderStatuses.Cancelled,
                            ["note"] = "The order is cancelled and its items went back to stock. The store has already posted a short cancellation notice in this chat, so just confirm briefly."
                        };
                        break;
                    }

                    default:
                        status = "Failed";
                        result = new JsonObject { ["error"] = $"Unknown tool '{name}'." };
                        break;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
            {
                // Business-rule failures go back to the model so it can explain them to the customer.
                status = "Failed";
                result = new JsonObject { ["error"] = ex.Message };
            }

            toolCalls.Add(new ToolCallRecord(name, args.ToJsonString(), result.ToJsonString(), status, checkId, refundId));

            return result;
        }

        private static string GetString(JsonObject args, string key)
        {
            return args[key] is JsonValue value && value.TryGetValue<string>(out var text)
                ? text
                : args[key]?.ToJsonString() ?? string.Empty;
        }

        private static decimal GetDecimal(JsonObject args, string key)
        {
            if (args[key] is JsonValue value)
            {
                if (value.TryGetValue<decimal>(out var number))
                {
                    return number;
                }

                if (value.TryGetValue<string>(out var text)
                    && decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out number))
                {
                    return number;
                }
            }

            return 0;
        }

        // ---------------------------------------------------------------- Knowledge & prompt

        private async Task<List<RetrievedArticle>> RetrieveArticlesAsync(string query)
        {
            var words = Regex.Matches(query.ToLowerInvariant(), @"\w+")
                .Select(match => match.Value)
                .Where(word => word.Length >= 3 && !_stopWords.Contains(word))
                .Distinct()
                .ToList();

            if (words.Count == 0)
            {
                return new List<RetrievedArticle>();
            }

            var articles = await _articleRepository.GetAllAsync();

            // Simple keyword match; can be replaced with a vector / Azure AI Search later.
            return articles
                .Where(article => string.Equals(article.Status, PublishedStatus, StringComparison.OrdinalIgnoreCase))
                .Select(article =>
                {
                    var title = article.Title.ToLowerInvariant();
                    var content = article.Content.ToLowerInvariant();
                    var hits = words.Count(w => title.Contains(w)) * 2 + words.Count(w => content.Contains(w));
                    var score = Math.Min(1m, Math.Round(hits / (3m * words.Count), 2));
                    return new RetrievedArticle(article, hits, score);
                })
                .Where(r => r.Hits > 0)
                .OrderByDescending(r => r.Hits)
                .Take(MaxArticles)
                .ToList();
        }

        // True when the text has any letter from the Arabic Unicode blocks.
        private static bool ContainsArabicLetters(string? text) =>
            !string.IsNullOrEmpty(text) && text.Any(c =>
                (c >= '\u0600' && c <= '\u06FF') || (c >= '\u0750' && c <= '\u077F')
                || (c >= '\uFB50' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF'));

        private static string BuildSystemPrompt(
            List<Intent> intents,
            List<SystemPolicy> policies,
            List<RetrievedArticle> articles,
            string customerMessage)
        {
            var prompt = new StringBuilder();

            prompt.AppendLine("You are the customer support assistant of Bayt El-Ateeq, an online store in Egypt that sells antiques, handmade wooden frames, brass and copper pieces, lamps, ceramics and home decor. Prices are in Egyptian pounds (EGP). Payment is cash on delivery.");
            prompt.AppendLine("Rules:");
            prompt.AppendLine("- Answer only from the knowledge articles, the store policies and the tool results below. Never invent order details, prices or policies.");
            prompt.AppendLine("- Use check_order_status to answer questions about an order.");
            prompt.AppendLine("- If the customer asks about an order without giving its number, call list_my_orders first. If they have exactly one order, check that one directly. If they have several, ask which one they mean and list the order numbers with their status. If they have none, tell them you could not find any orders on their account.");
            prompt.AppendLine("- Delivered (received), Cancelled and Refunded orders are closed. Do not list or mention them unless the customer asks about past, delivered, received, cancelled or refunded orders; only then call list_my_orders with include_closed set to true. If the customer has no active orders but has closed ones, say they have no active orders and offer to show their past orders.");
            prompt.AppendLine("- When the customer wants a refund but gives no order number, call list_my_orders with include_closed set to true, because only delivered orders can be refunded. A Refunded order already had its refund approved and cannot be refunded again.");
            prompt.AppendLine("- Before calling request_refund, repeat the order number, amount and reason and wait until the customer clearly confirms.");
            prompt.AppendLine("- You can cancel orders yourself with cancel_order; do not hand a cancellation over to a human. Only Pending or Processing orders can be cancelled. If the customer wants to cancel but gives no order number, call list_my_orders and ask which order they mean. Before calling cancel_order, repeat the order number and wait until the customer clearly confirms. If cancel_order fails, explain the reason it gives and, for a delivered order, offer a refund instead.");
            prompt.AppendLine("- If you cannot help, the customer is upset, or they ask for a human, set \"escalate\" to true.");
            prompt.AppendLine("- Reply briefly and politely, always in the same language and script as the customer's latest message. Arabic place names, addresses or tracking text in tool results do not change the reply language: keep them as they are inside a reply in the customer's language.");
            // Store data (locations, names) is Arabic, which can pull the model into Arabic; pin the language to the customer's own text.
            prompt.AppendLine(ContainsArabicLetters(customerMessage)
                ? "- The customer's latest message is written in Arabic script, so reply in Arabic."
                : "- The customer's latest message is NOT written in Arabic script, so do not reply in Arabic script; use the customer's language (English unless they clearly wrote in another language).");
            prompt.AppendLine();

            prompt.AppendLine("Store policies:");
            if (policies.Count == 0) prompt.AppendLine("(none)");
            foreach (var policy in policies)
            {
                prompt.AppendLine($"- {policy.PolicyName}: {policy.PolicyValue}");
            }
            prompt.AppendLine();

            prompt.AppendLine("Knowledge articles:");
            if (articles.Count == 0) prompt.AppendLine("(no relevant articles found)");
            foreach (var r in articles)
            {
                var content = r.Article.Content.Length > 2000 ? r.Article.Content[..2000] : r.Article.Content;
                prompt.AppendLine($"[Article {r.Article.ArticleId}] {r.Article.Title}\n{content}\n");
            }
            prompt.AppendLine();

            var intentNames = intents.Select(i => i.Name).DefaultIfEmpty(FallbackIntentName);
            prompt.AppendLine($"Known intents: {string.Join(", ", intentNames)}");
            prompt.AppendLine();

            prompt.AppendLine("When you are ready to reply to the customer, respond with ONLY this JSON object and nothing else:");
            prompt.AppendLine("""{"answer": "<message to the customer>", "intent": "<one known intent>", "confidence": <0.0-1.0, how sure you are the answer is correct and grounded>, "escalate": <true|false>, "escalation_reason": "<short reason or empty>", "used_article_ids": [<ids of articles you used>]}""");

            return prompt.ToString();
        }

        private static AgentDecision ParseDecision(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException("Gemini returned an empty answer.");
            }

            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');

            if (start >= 0 && end > start)
            {
                try
                {
                    var json = JsonNode.Parse(text[start..(end + 1)]) as JsonObject;
                    var answer = json?["answer"]?.GetValue<string>();

                    if (json != null && !string.IsNullOrWhiteSpace(answer))
                    {
                        var confidence = json["confidence"] is JsonValue c && c.TryGetValue<decimal>(out var value) ? value : 0.5m;

                        return new AgentDecision
                        {
                            Answer = answer.Trim(),
                            Intent = json["intent"]?.GetValue<string>() ?? FallbackIntentName,
                            Confidence = Math.Round(Math.Clamp(confidence, 0m, 1m), 2),
                            Escalate = json["escalate"] is JsonValue e && e.TryGetValue<bool>(out var escalate) && escalate,
                            EscalationReason = json["escalation_reason"]?.GetValue<string>(),
                            UsedArticleIds = (json["used_article_ids"] as JsonArray)?
                                .Select(n => n is JsonValue v && v.TryGetValue<int>(out var id) ? id : 0)
                                .Where(id => id > 0)
                                .ToHashSet() ?? new HashSet<int>()
                        };
                    }
                }
                catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
                {
                    // Fall through and treat the reply as plain text.
                }
            }

            // The model ignored the JSON format: use its text, with neutral confidence.
            return new AgentDecision { Answer = text.Trim(), Confidence = 0.5m };
        }

        // ---------------------------------------------------------------- Saving

        private async Task<int> EscalateAsync(Conversation conversation, string? reason)
        {
            // Reuse an open ticket instead of opening a new one for every message.
            foreach (var status in new[] { TicketStatuses.Open, TicketStatuses.InProgress })
            {
                var tickets = await _ticketService.GetTicketsByStatusAsync(status);
                var existing = tickets.FirstOrDefault(t => t.ConversationId == conversation.ConversationId);

                if (existing != null)
                {
                    return existing.TicketId;
                }
            }

            var ticket = await _ticketService.CreateTicketAsync(new CreateTicketDto
            {
                ConversationId = conversation.ConversationId,
                Priority = TicketPriorities.Medium,
                EscalationReason = string.IsNullOrWhiteSpace(reason) ? "Escalated by the AI assistant" : reason,
                ConvSummary = conversation.Summary
            });

            return ticket.TicketId;
        }

        private async Task<Intent> ResolveIntentAsync(string? name, List<Intent> intents)
        {
            var match = intents.FirstOrDefault(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? intents.FirstOrDefault(i => string.Equals(i.Name, FallbackIntentName, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                return match;
            }

            // AIResponse requires an intent, so make sure the fallback one exists.
            var fallback = new Intent
            {
                Name = FallbackIntentName,
                Description = "Fallback intent used by the AI agent when no other intent matches."
            };

            _intentRepository.Add(fallback);
            await _intentRepository.SaveChangesAsync();

            return fallback;
        }

        private async Task SaveEvidenceAsync(
            int responseId,
            List<RetrievedArticle> articles,
            HashSet<int> usedArticleIds,
            List<ToolCallRecord> toolCalls)
        {
            for (var i = 0; i < articles.Count; i++)
            {
                _responseArticleRepository.Add(new ResponseArticle
                {
                    ResponseId = responseId,
                    ArticleId = articles[i].Article.ArticleId,
                    RelevanceScore = articles[i].Score,
                    RankPosition = i + 1,
                    WasUsed = usedArticleIds.Contains(articles[i].Article.ArticleId)
                });
            }

            var executions = toolCalls
                .Select(call => (call, execution: new ToolExecution
                {
                    ResponseId = responseId,
                    ToolName = call.ToolName,
                    InputParams = call.InputParams,
                    OutputResult = call.OutputResult,
                    Status = call.Status,
                    ExecutedAt = DateTime.UtcNow
                }))
                .ToList();

            foreach (var (_, execution) in executions)
            {
                _toolExecutionRepository.Add(execution);
            }

            await _toolExecutionRepository.SaveChangesAsync();

            // Link the order check / refund created by each tool call back to its ToolExecution.
            foreach (var (call, execution) in executions)
            {
                if (call.CheckId is int checkId
                    && await _orderStatusCheckRepository.GetByIdAsync(checkId) is OrderStatusCheck check)
                {
                    check.ExecutionId = execution.ExecutionId;
                }

                if (call.RefundId is int refundId
                    && await _refundRequestRepository.GetByIdAsync(refundId) is RefundRequest refund)
                {
                    refund.ExecutionId = execution.ExecutionId;
                }
            }

            await _toolExecutionRepository.SaveChangesAsync();
        }

        // ---------------------------------------------------------------- Types

        private sealed record ToolCallRecord(string ToolName, string InputParams, string OutputResult, string Status, int? CheckId, int? RefundId);

        private sealed record RetrievedArticle(KnowledgeArticle Article, int Hits, decimal Score);

        private sealed class AgentDecision
        {
            public string Answer { get; set; } = string.Empty;
            public string Intent { get; set; } = FallbackIntentName;
            public decimal Confidence { get; set; }
            public bool Escalate { get; set; }
            public string? EscalationReason { get; set; }
            public HashSet<int> UsedArticleIds { get; set; } = new();
        }
    }
}
