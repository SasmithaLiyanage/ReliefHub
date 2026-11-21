using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class HumanDecisionConfiguration : IEntityTypeConfiguration<HumanDecision>
{
    public void Configure(EntityTypeBuilder<HumanDecision> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.AiRecommendationId);
        builder.HasIndex(x => x.DecidedAtUtc);
        builder.Property(x => x.Decision).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.DecidedByRole).HasMaxLength(100).IsRequired();
        builder.Property(x => x.FinalValue).HasMaxLength(2000);
        builder.Property(x => x.Reason).HasMaxLength(2000);
        builder.HasOne<AiRecommendation>().WithMany().HasForeignKey(x => x.AiRecommendationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
