using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class HouseholdMemberConfiguration : IEntityTypeConfiguration<HouseholdMember>
{
    public void Configure(EntityTypeBuilder<HouseholdMember> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.HouseholdProfileId);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Gender).HasMaxLength(40);
        builder.Property(x => x.Relationship).HasMaxLength(60).IsRequired();
        builder.Property(x => x.SpecialNeeds).HasMaxLength(1000);
        builder.HasOne<HouseholdProfile>().WithMany(x => x.Members).HasForeignKey(x => x.HouseholdProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}
