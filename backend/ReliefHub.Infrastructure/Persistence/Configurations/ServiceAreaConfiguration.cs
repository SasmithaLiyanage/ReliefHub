using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class ServiceAreaConfiguration : IEntityTypeConfiguration<ServiceArea>
{
    public void Configure(EntityTypeBuilder<ServiceArea> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CrisisEventId);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CenterLatitude).HasPrecision(9, 6);
        builder.Property(x => x.CenterLongitude).HasPrecision(9, 6);
        builder.Property(x => x.RadiusKm).HasPrecision(18, 2);
        builder.Property(x => x.BoundaryGeoJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.Type).HasMaxLength(50).IsRequired();
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
    }
}
