using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class ShelterAllocationConfiguration : IEntityTypeConfiguration<ShelterAllocation>
{
    public void Configure(EntityTypeBuilder<ShelterAllocation> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ShelterId);
        builder.HasIndex(x => x.HouseholdProfileId);
        builder.HasIndex(x => x.RequestId);
        builder.HasIndex(x => x.Status);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("CK_ShelterAllocation_PeopleCount", "[PeopleCount] > 0"));
        builder.HasOne<Shelter>().WithMany().HasForeignKey(x => x.ShelterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HouseholdProfile>().WithMany().HasForeignKey(x => x.HouseholdProfileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AiRecommendation>().WithMany().HasForeignKey(x => x.AiRecommendationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AllocatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
