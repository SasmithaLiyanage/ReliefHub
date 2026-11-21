using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class ShelterFacilityConfiguration : IEntityTypeConfiguration<ShelterFacility>
{
    public void Configure(EntityTypeBuilder<ShelterFacility> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ShelterId);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasOne<Shelter>().WithMany().HasForeignKey(x => x.ShelterId).OnDelete(DeleteBehavior.Cascade);
    }
}
