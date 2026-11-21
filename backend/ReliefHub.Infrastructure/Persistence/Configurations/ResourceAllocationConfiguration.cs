using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class ResourceAllocationConfiguration : IEntityTypeConfiguration<ResourceAllocation>
{
    public void Configure(EntityTypeBuilder<ResourceAllocation> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.RequestId);
        builder.HasIndex(x => x.InventoryItemId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.Property(x => x.Quantity).HasPrecision(18, 2);
        builder.Property(x => x.RecipientLabel).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.PriorityScoreAtAllocation).HasPrecision(5, 2);
        builder.ToTable(t => t.HasCheckConstraint("CK_ResourceAllocation_Quantity", "[Quantity] > 0"));
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryItem>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ResourceAllocation>().WithMany().HasForeignKey(x => x.AlternativeOfAllocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AiRecommendation>().WithMany().HasForeignKey(x => x.AiRecommendationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AllocatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
