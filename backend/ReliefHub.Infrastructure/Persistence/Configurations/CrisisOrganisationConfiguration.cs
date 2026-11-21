using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class CrisisOrganisationConfiguration : IEntityTypeConfiguration<CrisisOrganisation>
{
    public void Configure(EntityTypeBuilder<CrisisOrganisation> builder)
    {
        builder.HasKey(x => new { x.CrisisEventId, x.OrganisationId });
        builder.HasIndex(x => x.OrganisationId);
        builder.Property(x => x.ParticipationRole).HasMaxLength(100).IsRequired();
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Organisation>().WithMany().HasForeignKey(x => x.OrganisationId).OnDelete(DeleteBehavior.Restrict);
    }
}
