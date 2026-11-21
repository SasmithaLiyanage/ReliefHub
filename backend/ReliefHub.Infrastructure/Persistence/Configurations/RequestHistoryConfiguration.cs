using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class RequestHistoryConfiguration : IEntityTypeConfiguration<RequestHistory>
{
    public void Configure(EntityTypeBuilder<RequestHistory> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.RequestId);
        builder.HasIndex(x => x.TimestampUtc);
        builder.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Note).HasMaxLength(2000);
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
