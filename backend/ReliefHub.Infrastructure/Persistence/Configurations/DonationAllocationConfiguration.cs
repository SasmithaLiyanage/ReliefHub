using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class DonationAllocationConfiguration : IEntityTypeConfiguration<DonationAllocation>
{
    public void Configure(EntityTypeBuilder<DonationAllocation> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.DonationId);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => x.AllocatedAtUtc);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Purpose).HasMaxLength(1000).IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("CK_DonationAllocation_Amount", "[Amount] > 0"));
        builder.HasOne<Donation>().WithMany().HasForeignKey(x => x.DonationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ResourceAllocation>().WithMany().HasForeignKey(x => x.ResourceAllocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
