using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class RouteCacheConfiguration : IEntityTypeConfiguration<RouteCache>
{
    public void Configure(EntityTypeBuilder<RouteCache> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OriginLatitude, x.OriginLongitude, x.DestinationLatitude, x.DestinationLongitude });
        builder.HasIndex(x => x.ExpiresAtUtc);
        builder.Property(x => x.OriginLatitude).HasPrecision(9, 6);
        builder.Property(x => x.OriginLongitude).HasPrecision(9, 6);
        builder.Property(x => x.DestinationLatitude).HasPrecision(9, 6);
        builder.Property(x => x.DestinationLongitude).HasPrecision(9, 6);
        builder.Property(x => x.DistanceKm).HasPrecision(8, 2);
        builder.Property(x => x.Provider).HasMaxLength(100).IsRequired();
    }
}
