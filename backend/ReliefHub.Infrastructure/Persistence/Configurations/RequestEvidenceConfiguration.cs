using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class RequestEvidenceConfiguration : IEntityTypeConfiguration<RequestEvidence>
{
    public void Configure(EntityTypeBuilder<RequestEvidence> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.RequestId);
        builder.HasIndex(x => x.UploadedAtUtc);
        builder.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.StoredFileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
    }
}
