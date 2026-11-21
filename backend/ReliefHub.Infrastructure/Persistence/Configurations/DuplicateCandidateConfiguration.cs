using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class DuplicateCandidateConfiguration : IEntityTypeConfiguration<DuplicateCandidate>
{
    public void Configure(EntityTypeBuilder<DuplicateCandidate> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.RequestId, x.CandidateRequestId }).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.Property(x => x.SimilarityScore).HasPrecision(5, 4);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.CandidateRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
