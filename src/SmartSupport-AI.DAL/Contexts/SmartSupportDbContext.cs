using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.DAL.Contexts
{
    public class SmartSupportDbContext : IdentityDbContext<User, IdentityRole<int>, int>
    {
        public SmartSupportDbContext(DbContextOptions<SmartSupportDbContext> options) : base(options) { }
        public DbSet<Customer> Customers { get; set; } = null!;
        public DbSet<SupportAgent> SupportAgents { get; set; } = null!;
        public DbSet<Administrator> Administrators { get; set; } = null!;
        public DbSet<Conversation> Conversations { get; set; } = null!;
        public DbSet<Message> Messages { get; set; } = null!;
        public DbSet<Attachment> Attachments { get; set; } = null!;
        public DbSet<CustomerFeedback> CustomerFeedbacks { get; set; } = null!;
        public DbSet<ActionLog> ActionLogs { get; set; } = null!;
        public DbSet<AIConfiguration> AIConfigurations { get; set; } = null!;
        public DbSet<Intent> Intents { get; set; } = null!;
        public DbSet<AIResponse> AIResponses { get; set; } = null!;
        public DbSet<ToolExecution> ToolExecutions { get; set; } = null!;
        public DbSet<ArticleCategory> ArticleCategories { get; set; } = null!;
        public DbSet<KnowledgeArticle> KnowledgeArticles { get; set; } = null!;
        public DbSet<ResponseArticle> ResponseArticles { get; set; } = null!;
        public DbSet<SystemPolicy> SystemPolicies { get; set; } = null!;
        public DbSet<PerformanceMetric> PerformanceMetrics { get; set; } = null!;
        public DbSet<SupportTicket> SupportTickets { get; set; } = null!;
        public DbSet<TicketAssignment> TicketAssignments { get; set; } = null!;
        public DbSet<TicketStatusHistory> TicketStatusHistories { get; set; } = null!;
        public DbSet<InternalNote> InternalNotes { get; set; } = null!;
        public DbSet<Order> Orders { get; set; } = null!;
        public DbSet<OrderStatusCheck> OrderStatusChecks { get; set; } = null!;
        public DbSet<RefundRequest> RefundRequests { get; set; } = null!;
        public DbSet<RefundStatusHistory> RefundStatusHistories { get; set; } = null!;
        public DbSet<ProductCategory> ProductCategories { get; set; } = null!;
        public DbSet<Product> Products { get; set; } = null!;
        public DbSet<OrderItem> OrderItems { get; set; } = null!;
        public DbSet<OrderTrackingEvent> OrderTrackingEvents { get; set; } = null!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(
                typeof(SmartSupportDbContext).Assembly
            );
        }
    }
}
