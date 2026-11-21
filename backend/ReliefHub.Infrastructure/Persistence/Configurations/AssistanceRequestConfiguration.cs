using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class AssistanceRequestConfiguration : IEntityTypeConfiguration<AssistanceRequest>
{
    public void Configure(EntityTypeBuilder<AssistanceRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ReferenceNumber).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
        builder.Property(x => x.ReferenceNumber).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.DeclaredPriority).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Language).HasMaxLength(10).IsRequired();
        builder.Property(x => x.AddressText).HasMaxLength(500).IsRequired();
        builder.Property(x => x.District).HasMaxLength(100);
        builder.Property(x => x.Province).HasMaxLength(100);
        builder.Property(x => x.SpecialNeedsJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.AssignedTeam).HasMaxLength(120);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.PriorityScore).HasPrecision(5, 2);
        builder.Property(x => x.SuspiciousReason).HasMaxLength(1000);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(200);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.RequesterUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HouseholdProfile>().WithMany().HasForeignKey(x => x.HouseholdProfileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OperationalArea>().WithMany().HasForeignKey(x => x.OperationalAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedCaseManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.DuplicateOfRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.MergedIntoRequestId).OnDelete(DeleteBehavior.Restrict);
    }
}
