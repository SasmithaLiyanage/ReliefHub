using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class VolunteerTaskConfiguration : IEntityTypeConfiguration<VolunteerTask>
{
    public void Configure(EntityTypeBuilder<VolunteerTask> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CrisisEventId);
        builder.HasIndex(x => x.OperationalAreaId);
        builder.HasIndex(x => x.RequestId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.AddressText).HasMaxLength(500);
        builder.Property(x => x.District).HasMaxLength(100);
        builder.Property(x => x.Province).HasMaxLength(100);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_VolunteerTask_VolunteersNeeded", "[VolunteersNeeded] > 0");
            t.HasCheckConstraint("CK_VolunteerTask_EndUtc", "[EndsAtUtc] > [StartsAtUtc]");
        });
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OperationalArea>().WithMany().HasForeignKey(x => x.OperationalAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Skill>().WithMany().HasForeignKey(x => x.RequiredSkillId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
