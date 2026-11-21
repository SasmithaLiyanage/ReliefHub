using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class OperationalAreaConfiguration : IEntityTypeConfiguration<OperationalArea>
{
    public void Configure(EntityTypeBuilder<OperationalArea> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CrisisEventId);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Country).HasMaxLength(100).IsRequired();
        builder.Property(x => x.CenterLatitude).HasPrecision(9, 6);
        builder.Property(x => x.CenterLongitude).HasPrecision(9, 6);
        builder.Property(x => x.RadiusKm).HasPrecision(18, 2);
        builder.Property(x => x.BoundaryGeoJson).HasColumnType("nvarchar(max)");
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Organisation>().WithMany().HasForeignKey(x => x.ManagedByOrganisationId).OnDelete(DeleteBehavior.Restrict);
    }
}
