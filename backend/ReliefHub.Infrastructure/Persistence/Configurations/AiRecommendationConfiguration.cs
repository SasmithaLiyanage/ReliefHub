using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class AiRecommendationConfiguration : IEntityTypeConfiguration<AiRecommendation>
{
    public void Configure(EntityTypeBuilder<AiRecommendation> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.Type);
        builder.HasIndex(x => x.RequestId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.TargetEntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ModelName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.ModelVersion).HasMaxLength(80).IsRequired();
        builder.Property(x => x.InputSummary).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.OutputJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.SuggestedValue).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.ConfidenceScore).HasPrecision(5, 4);
        builder.Property(x => x.Rationale).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
    }
}
