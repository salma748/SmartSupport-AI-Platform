using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.DAL.Configurations
{
    public class OrderTrackingEventConfiguration : IEntityTypeConfiguration<OrderTrackingEvent>
    {
        public void Configure(EntityTypeBuilder<OrderTrackingEvent> builder)
        {
            builder.HasKey(e => e.OrderTrackingEventId);
            builder.Property(e => e.Status).IsRequired().HasMaxLength(50);
            builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
            builder.Property(e => e.Location).IsRequired().HasMaxLength(200);

            builder.HasOne(e => e.Order)
                .WithMany(o => o.TrackingEvents)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
