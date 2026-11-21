using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class ExpenditureConfiguration : IEntityTypeConfiguration<Expenditure>
{
    public void Configure(EntityTypeBuilder<Expenditure> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CampaignId);
        builder.HasIndex(x => x.SpentAtUtc);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(100).IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("CK_Expenditure_Amount", "[Amount] > 0"));
        builder.HasOne<Campaign>().WithMany().HasForeignKey(x => x.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
