using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.DAL.Configurations
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.ToTable("Users");

            builder.Property(e => e.FullName)
                .IsRequired();

            builder.Property(e => e.Status)
                .IsRequired();

            builder.Property(e => e.CreatedAt)
                .IsRequired();

            builder.HasMany<Attachment>()
                .WithOne(e => e.Uploader)
                .HasForeignKey(e => e.UploadedBy)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasMany<TicketStatusHistory>()
                .WithOne(e => e.ChangedByUser)
                .HasForeignKey(e => e.ChangedBy)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
