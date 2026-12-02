using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using SmartSupport_AI.BLL.DTOs.AI;
using SmartSupport_AI.BLL.Services.Classes.AI;
using SmartSupport_AI.BLL.Services.Interfaces.AI;
using SmartSupport_AI.BLL.Services.Classes.Authentication;
using SmartSupport_AI.BLL.Services.Interfaces.Authentication;
using SmartSupport_AI.BLL.Services.Classes.Conversations;
using SmartSupport_AI.BLL.Services.Classes.KnowledgeBase;
using SmartSupport_AI.BLL.Services.Classes.Orders;
using SmartSupport_AI.BLL.Services.Classes.Tickets;
using SmartSupport_AI.BLL.Services.Classes.Users;
using SmartSupport_AI.BLL.Services.Interfaces.Conversations;
using SmartSupport_AI.BLL.Services.Interfaces.KnowledgeBase;
using SmartSupport_AI.BLL.Services.Interfaces.Orders;
using SmartSupport_AI.BLL.Services.Interfaces.Tickets;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.DAL.Contexts;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Classes;
using SmartSupport_AI.DAL.Repositories.Classes.Conversations;
using SmartSupport_AI.DAL.Repositories.Classes.KnowledgeBase;
using SmartSupport_AI.DAL.Repositories.Classes.Orders;
using SmartSupport_AI.DAL.Repositories.Classes.Tickets;
using SmartSupport_AI.DAL.Repositories.Classes.Users;
using SmartSupport_AI.DAL.Repositories.Interfaces;
using SmartSupport_AI.DAL.Repositories.Interfaces.Conversations;
using SmartSupport_AI.DAL.Repositories.Interfaces.KnowledgeBase;
using SmartSupport_AI.DAL.Repositories.Interfaces.Orders;
using SmartSupport_AI.DAL.Repositories.Interfaces.Tickets;
using SmartSupport_AI.DAL.Repositories.Interfaces.Users;
using SmartSupport_AI.PL.Hubs;
using SmartSupport_AI.PL.Services.FileStorage;

namespace SmartSupport_AI.PL
{
    public class Program
    {
        static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

            builder.Services.AddDbContext<SmartSupportDbContext>(options =>
                options.UseSqlServer(connectionString));

            builder.Services
                .AddIdentity<User, IdentityRole<int>>()
                .AddEntityFrameworkStores<SmartSupportDbContext>()
                .AddDefaultTokenProviders();

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/AccessDenied";
                options.ExpireTimeSpan = TimeSpan.FromHours(2);
                options.SlidingExpiration = true;
            });

            // Generic Repository
            builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

            // Authentication module
            builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();

            // Users module
            builder.Services.AddScoped<IUserRepository, UserRepository>();
            builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
            builder.Services.AddScoped<ISupportAgentRepository, SupportAgentRepository>();
            builder.Services.AddScoped<IAdministratorRepository, AdministratorRepository>();

            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddScoped<ICustomerService, CustomerService>();
            builder.Services.AddScoped<ISupportAgentService, SupportAgentService>();
            builder.Services.AddScoped<IAdministratorService, AdministratorService>();

            // Knowledge Base module
            builder.Services.AddScoped<IKnowledgeArticleRepository, KnowledgeArticleRepository>();
            builder.Services.AddScoped<IArticleCategoryRepository, ArticleCategoryRepository>();
            builder.Services.AddScoped<IIntentRepository, IntentRepository>();
            builder.Services.AddScoped<IAIConfigurationRepository, AIConfigurationRepository>();
            builder.Services.AddScoped<ISystemPolicyRepository, SystemPolicyRepository>();

            builder.Services.AddScoped<IKnowledgeArticleService, KnowledgeArticleService>();
            builder.Services.AddScoped<IArticleCategoryService, ArticleCategoryService>();
            builder.Services.AddScoped<IIntentService, IntentService>();
            builder.Services.AddScoped<IAIConfigurationService, AIConfigurationService>();
            builder.Services.AddScoped<ISystemPolicyService, SystemPolicyService>();

            // Conversations & Messaging module
            builder.Services.AddScoped<IConversationRepository, ConversationRepository>();
            builder.Services.AddScoped<IMessageRepository, MessageRepository>();
            builder.Services.AddScoped<IConversationService, ConversationService>();
            builder.Services.AddScoped<IMessageService, MessageService>();
            builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
            builder.Services.AddScoped<IAttachmentService, AttachmentService>();
            builder.Services.AddScoped<IAttachmentRepository, AttachmentRepository>();

            // Tickets module
            builder.Services.AddScoped<ISupportTicketRepository, SupportTicketRepository>();
            builder.Services.AddScoped<ITicketAssignmentRepository, TicketAssignmentRepository>();
            builder.Services.AddScoped<IInternalNoteRepository, InternalNoteRepository>();
            builder.Services.AddScoped<ITicketStatusHistoryRepository, TicketStatusHistoryRepository>();

            builder.Services.AddScoped<ITicketService, TicketService>();
            builder.Services.AddScoped<IInternalNoteService, InternalNoteService>();

            // Orders module
            builder.Services.AddScoped<IOrderRepository, OrderRepository>();
            builder.Services.AddScoped<IOrderStatusCheckRepository, OrderStatusCheckRepository>();
            builder.Services.AddScoped<IRefundRequestRepository, RefundRequestRepository>();
            builder.Services.AddScoped<IRefundStatusHistoryRepository, RefundStatusHistoryRepository>();

            builder.Services.AddScoped<IOrderService, OrderService>();
            builder.Services.AddScoped<IRefundService, RefundService>();

            // AI Agent module (Gemini)
            builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection("Gemini"));
            builder.Services.AddHttpClient<IGeminiClient, GeminiClient>(client =>
                client.Timeout = TimeSpan.FromSeconds(60));

            builder.Services.AddScoped<IAIResponseRepository, AIResponseRepository>();
            builder.Services.AddScoped<IToolExecutionRepository, ToolExecutionRepository>();
            builder.Services.AddScoped<IResponseArticleRepository, ResponseArticleRepository>();

            builder.Services.AddScoped<IAIAgentService, AIAgentService>();

            // Add services to the container.
            builder.Services.AddSignalR();
            builder.Services.AddControllersWithViews();

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var roleManager = scope.ServiceProvider
                    .GetRequiredService<RoleManager<IdentityRole<int>>>();

                string[] roles =
                {
                    "Customer",
                    "SupportAgent",
                    "Administrator"
                };

                foreach (var role in roles)
                {
                    if (!await roleManager.RoleExistsAsync(role))
                    {
                        await roleManager.CreateAsync(new IdentityRole<int>(role));
                    }
                }
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
            }
            app.UseRouting();

            app.UseAuthentication();

            app.UseAuthorization();

            app.MapHub<ChatHub>("/chatHub");

            app.MapStaticAssets();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.Run();
        }
    }
}
