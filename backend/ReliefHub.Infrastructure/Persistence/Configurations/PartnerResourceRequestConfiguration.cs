using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class PartnerResourceRequestConfiguration : IEntityTypeConfiguration<PartnerResourceRequest>
{
    public void Configure(EntityTypeBuilder<PartnerResourceRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.RequestingOrganisationId);
        builder.HasIndex(x => x.PartnerOrganisationId);
        builder.HasIndex(x => x.ResourceTypeId);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.Property(x => x.Quantity).HasPrecision(18, 2);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("CK_PartnerResourceRequest_Quantity", "[Quantity] > 0"));
        builder.HasOne<Organisation>().WithMany().HasForeignKey(x => x.RequestingOrganisationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Organisation>().WithMany().HasForeignKey(x => x.PartnerOrganisationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ResourceType>().WithMany().HasForeignKey(x => x.ResourceTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
