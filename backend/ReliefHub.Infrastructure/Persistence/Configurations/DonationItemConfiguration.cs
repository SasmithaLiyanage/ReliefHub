using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class DonationItemConfiguration : IEntityTypeConfiguration<DonationItem>
{
    public void Configure(EntityTypeBuilder<DonationItem> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.DonationId);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 2);
        builder.Property(x => x.Unit).HasMaxLength(40).IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("CK_DonationItem_Quantity", "[Quantity] > 0"));
        builder.HasOne<Donation>().WithMany(x => x.Items).HasForeignKey(x => x.DonationId).OnDelete(DeleteBehavior.Cascade);
    }
}
