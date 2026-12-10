using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSupport_AI.DAL.Contexts;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.PL.Infrastructure
{
    /// <summary>
    /// Bootstrap data the application cannot create itself: the backend has no admin/agent registration
    /// and no AI-configuration management, yet conversations require an active AIConfiguration.
    /// Credentials come ONLY from configuration (user-secrets / environment variables), never from source.
    /// Nothing is created unless the Seed:* values are provided. Existing rows are never modified.
    /// </summary>
    public static class DbSeeder
    {
        public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
        {
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
            var db = services.GetRequiredService<SmartSupportDbContext>();
            var userManager = services.GetRequiredService<UserManager<User>>();

            var adminEmail = configuration["Seed:AdminEmail"];
            var adminPassword = configuration["Seed:AdminPassword"];

            if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
            {
                var admin = await EnsureUserAsync(userManager, adminEmail, adminPassword,
                    configuration["Seed:AdminFullName"] ?? "Administrator", AppRoles.Administrator, logger);

                if (admin != null && !await db.Administrators.AnyAsync(a => a.UserId == admin.Id))
                {
                    db.Administrators.Add(new Administrator { UserId = admin.Id, AccessLevel = "Full" });
                    await db.SaveChangesAsync();
                }
            }

            var agentEmail = configuration["Seed:AgentEmail"];
            var agentPassword = configuration["Seed:AgentPassword"];

            if (!string.IsNullOrWhiteSpace(agentEmail) && !string.IsNullOrWhiteSpace(agentPassword))
            {
                var agent = await EnsureUserAsync(userManager, agentEmail, agentPassword,
                    configuration["Seed:AgentFullName"] ?? "Support Agent", AppRoles.SupportAgent, logger);

                if (agent != null && !await db.SupportAgents.AnyAsync(a => a.UserId == agent.Id))
                {
                    db.SupportAgents.Add(new SupportAgent
                    {
                        UserId = agent.Id,
                        Department = "General Support",
                        SkillLevel = "Standard",
                        Availability = "Available"
                    });
                    await db.SaveChangesAsync();
                }
            }

            // The first AI configuration (needed before any customer can start a conversation).
            if (!await db.AIConfigurations.AnyAsync())
            {
                var firstAdmin = await db.Administrators.OrderBy(a => a.AdminId).FirstOrDefaultAsync();
                if (firstAdmin == null)
                {
                    logger.LogWarning("No AI configuration exists and no administrator could be seeded. " +
                        "Set Seed:AdminEmail and Seed:AdminPassword, otherwise customers cannot start conversations.");
                    return;
                }

                db.AIConfigurations.Add(new AIConfiguration
                {
                    CreatedBy = firstAdmin.AdminId,
                    VersionNumber = "1.0",
                    ModelName = configuration["Gemini:DefaultModel"] ?? "gemini-3.5-flash-lite",
                    MinConfidence = 0.75m,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
                logger.LogInformation("Created the initial active AI configuration (version 1.0).");
            }

            if (configuration.GetValue<bool>("Seed:DemoData"))
            {
                await SeedDemoDataAsync(db, userManager, configuration, logger);
            }
        }

        /// <summary>
        /// Optional sample content (Seed:DemoData = true), only added to tables that are still empty.
        /// The article and policy texts are PLACEHOLDERS for the business owner to replace in the admin dashboard.
        /// </summary>
        private static async Task SeedDemoDataAsync(SmartSupportDbContext db, UserManager<User> userManager,
            IConfiguration configuration, ILogger logger)
        {
            var admin = await db.Administrators.OrderBy(a => a.AdminId).FirstOrDefaultAsync();
            if (admin == null)
            {
                logger.LogWarning("Seed:DemoData needs an administrator (Seed:AdminEmail / Seed:AdminPassword). Skipped.");
                return;
            }

            if (!await db.Intents.AnyAsync())
            {
                db.Intents.AddRange(
                    new Intent { Name = "Order Status", Description = "Customer asks where an order is or what its status is." },
                    new Intent { Name = "Refund Request", Description = "Customer wants to return an item or get money back." },
                    new Intent { Name = "Account", Description = "Questions about the customer's account or profile." },
                    new Intent { Name = "General", Description = "Fallback intent used by the AI agent when no other intent matches." });
                await db.SaveChangesAsync();
            }

            if (!await db.ArticleCategories.AnyAsync())
            {
                var shipping = new ArticleCategory { Name = "Orders & Shipping", Description = "Tracking and delivery." };
                var returns = new ArticleCategory { Name = "Returns & Refunds", Description = "Returning items and getting refunds." };
                var account = new ArticleCategory { Name = "Account & Profile", Description = "Managing your account." };
                db.ArticleCategories.AddRange(shipping, returns, account);
                await db.SaveChangesAsync();

                if (!await db.KnowledgeArticles.AnyAsync())
                {
                    KnowledgeArticle Article(ArticleCategory category, string title, string content) => new()
                    {
                        CategoryId = category.CategoryId,
                        CreatedBy = admin.AdminId,
                        Title = title,
                        Content = content,
                        Status = "Published",
                        UpdatedAt = DateTime.UtcNow
                    };

                    db.KnowledgeArticles.AddRange(
                        Article(shipping, "How to track your order",
                            "Sample article. Open My orders in your account to see the current status of each order (Pending, Processing, Shipped, Delivered or Cancelled). You can also ask the assistant for the status of an order by giving its order number."),
                        Article(shipping, "Delivery times",
                            "Sample article. Delivery times depend on the shipping option and your location. Replace this text with your real delivery information."),
                        Article(returns, "How to request a refund",
                            "Sample article. Refunds can be requested for delivered orders. Open My orders, choose Request refund next to the order, enter the amount and the reason. A support team member reviews the request and its status is shown under Support tickets."),
                        Article(returns, "Refund status meanings",
                            "Sample article. Pending: waiting for review. Approved: accepted, payment not yet sent. Completed: money returned. Rejected: not accepted. Failed: the payment could not be sent."),
                        Article(account, "Update your account details",
                            "Sample article. Contact support to change your name, phone number or preferred language."),
                        Article(account, "Talking to a human agent",
                            "Sample article. If the assistant cannot answer, it passes your conversation to a human support agent, who replies in the same conversation."));
                    await db.SaveChangesAsync();
                }
            }

            if (!await db.SystemPolicies.AnyAsync())
            {
                db.SystemPolicies.AddRange(
                    new SystemPolicy
                    {
                        PolicyName = "Refund policy",
                        PolicyValue = "Sample policy. Refunds can be requested for delivered orders up to the order total. Replace with your real policy.",
                        UpdatedBy = admin.AdminId,
                        UpdatedAt = DateTime.UtcNow
                    },
                    new SystemPolicy
                    {
                        PolicyName = "Support hours",
                        PolicyValue = "Sample policy. A human agent replies during business hours. Replace with your real hours.",
                        UpdatedBy = admin.AdminId,
                        UpdatedAt = DateTime.UtcNow
                    });
                await db.SaveChangesAsync();
            }

            // A ready-made customer with a few orders (credentials come from configuration only).
            var demoEmail = configuration["Seed:DemoCustomerEmail"];
            var demoPassword = configuration["Seed:DemoCustomerPassword"];

            if (!string.IsNullOrWhiteSpace(demoEmail) && !string.IsNullOrWhiteSpace(demoPassword))
            {
                var user = await EnsureUserAsync(userManager, demoEmail, demoPassword,
                    configuration["Seed:DemoCustomerFullName"] ?? "Demo Customer", AppRoles.Customer, logger);

                if (user != null)
                {
                    var customer = await db.Customers.FirstOrDefaultAsync(c => c.UserId == user.Id);
                    if (customer == null)
                    {
                        customer = new Customer { UserId = user.Id, PreferredLanguage = "English", RegisteredAt = DateTime.UtcNow };
                        db.Customers.Add(customer);
                        await db.SaveChangesAsync();
                    }
                    // Demo orders are created by StoreSeeder (they need shipping details and items).
                }
            }
        }

        private static async Task<User?> EnsureUserAsync(UserManager<User> userManager, string email, string password,
            string fullName, string role, ILogger logger)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user != null) return user;

            user = new User
            {
                FullName = fullName,
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                Status = "Active",
                CreatedAt = DateTime.UtcNow
            };

            var created = await userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                logger.LogError("Could not seed {Role} '{Email}': {Errors}", role, email,
                    string.Join("; ", created.Errors.Select(e => e.Description)));
                return null;
            }

            await userManager.AddToRoleAsync(user, role);
            return user;
        }
    }
}
