using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class EmergencyAnnouncementConfiguration : IEntityTypeConfiguration<EmergencyAnnouncement>
{
    public void Configure(EntityTypeBuilder<EmergencyAnnouncement> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => x.OperationalAreaId);
        builder.HasIndex(x => x.PublishedAtUtc);
        builder.Property(x => x.Title).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Message).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.Languages).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OperationalArea>().WithMany().HasForeignKey(x => x.OperationalAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
