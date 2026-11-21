using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class ShelterConfiguration : IEntityTypeConfiguration<Shelter>
{
    public void Configure(EntityTypeBuilder<Shelter> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.OrganisationId);
        builder.HasIndex(x => x.OperationalAreaId);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.AddressText).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.ContactPhone).HasMaxLength(40);
        builder.Property(x => x.ContactPerson).HasMaxLength(120);
        builder.Property(x => x.District).HasMaxLength(100);
        builder.Property(x => x.Province).HasMaxLength(100);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Shelter_Capacity", "[Capacity] >= 0");
            t.HasCheckConstraint("CK_Shelter_CurrentOccupancy", "[CurrentOccupancy] >= 0 AND [CurrentOccupancy] <= [Capacity]");
        });
        builder.HasOne<Organisation>().WithMany().HasForeignKey(x => x.OrganisationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OperationalArea>().WithMany().HasForeignKey(x => x.OperationalAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ManagerUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
