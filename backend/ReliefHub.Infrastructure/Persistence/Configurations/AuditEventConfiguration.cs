using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.TimestampUtc);
        builder.HasIndex(x => x.ActorUserId);
        builder.Property(x => x.Action).HasMaxLength(60).IsRequired();
        builder.Property(x => x.ActorName).HasMaxLength(120);
        builder.Property(x => x.ActorRole).HasMaxLength(40);
        builder.Property(x => x.EntityType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(60);
        builder.Property(x => x.IpAddress).HasMaxLength(60);
        builder.Property(x => x.Details).HasColumnType("nvarchar(max)");
        builder.Property(x => x.OriginalValue).HasColumnType("nvarchar(max)");
        builder.Property(x => x.NewValue).HasColumnType("nvarchar(max)");
    }
}
