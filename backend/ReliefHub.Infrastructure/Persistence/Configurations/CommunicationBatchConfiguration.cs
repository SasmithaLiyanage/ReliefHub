using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class CommunicationBatchConfiguration : IEntityTypeConfiguration<CommunicationBatch>
{
    public void Configure(EntityTypeBuilder<CommunicationBatch> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Body).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.Language).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_CommunicationBatch_RecipientCount", "[RecipientCount] >= 0");
            t.HasCheckConstraint("CK_CommunicationBatch_DeliveredCount", "[DeliveredCount] >= 0");
            t.HasCheckConstraint("CK_CommunicationBatch_FailedCount", "[FailedCount] >= 0");
        });
        builder.HasOne<CommunicationTemplate>().WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
    }
}
