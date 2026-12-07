using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopSphere.Core.Entities;

namespace ShopSphere.Data.Configurations;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(m => m.Payload).IsRequired();
        builder.Property(m => m.LastError).HasMaxLength(2000);
        builder.Property(m => m.TraceParent).HasMaxLength(100).IsUnicode(false);

        // The dispatcher's claim query only ever looks at unprocessed rows that are due; a filtered index
        // keeps it small no matter how much processed history accumulates.
        builder.HasIndex(m => new { m.NextAttemptAt, m.OccurredAt })
            .HasFilter("[ProcessedAt] IS NULL")
            .IncludeProperties(m => m.AttemptCount)
            .HasDatabaseName("IX_OutboxMessages_Pending");
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.Property(n => n.Title).HasMaxLength(150).IsRequired();
        builder.Property(n => n.Message).HasMaxLength(1000).IsRequired();
        builder.Property(n => n.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        // Idempotent consumer: the same outbox message can never notify the same user twice.
        builder.HasIndex(n => new { n.SourceMessageId, n.UserId }).IsUnique();
        builder.HasIndex(n => new { n.UserId, n.CreatedAt });

        builder.HasOne(n => n.User)
            .WithMany()
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
