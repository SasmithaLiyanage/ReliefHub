using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class AssistanceFeedbackConfiguration : IEntityTypeConfiguration<AssistanceFeedback>
{
    public void Configure(EntityTypeBuilder<AssistanceFeedback> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.RequestId).IsUnique();
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.Property(x => x.Comment).HasMaxLength(2000);
        builder.ToTable(t => t.HasCheckConstraint("CK_AssistanceFeedback_Rating", "[Rating] BETWEEN 1 AND 5"));
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
    }
}
