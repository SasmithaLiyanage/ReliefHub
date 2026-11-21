using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class KpiSnapshotConfiguration : IEntityTypeConfiguration<KpiSnapshot>
{
    public void Configure(EntityTypeBuilder<KpiSnapshot> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => new { x.MetricName, x.CapturedAtUtc });
        builder.Property(x => x.MetricName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Value).HasPrecision(18, 4);
        builder.Property(x => x.DimensionJson).HasColumnType("nvarchar(max)");
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
    }
}
