using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class DispatchRecordConfiguration : IEntityTypeConfiguration<DispatchRecord>
{
    public void Configure(EntityTypeBuilder<DispatchRecord> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ResourceAllocationId);
        builder.HasIndex(x => x.Status);
        builder.Property(x => x.VehicleDescription).HasMaxLength(200).IsRequired();
        builder.Property(x => x.DriverName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.DriverPhone).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.RouteDistanceKm).HasPrecision(8, 2);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.HasOne<ResourceAllocation>().WithMany().HasForeignKey(x => x.ResourceAllocationId).OnDelete(DeleteBehavior.Restrict);
    }
}
