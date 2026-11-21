using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class TaskAssignmentConfiguration : IEntityTypeConfiguration<TaskAssignment>
{
    public void Configure(EntityTypeBuilder<TaskAssignment> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.VolunteerTaskId, x.VolunteerId }).IsUnique();
        builder.HasIndex(x => x.VolunteerId);
        builder.HasIndex(x => x.Status);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.MatchScore).HasPrecision(5, 4);
        builder.Property(x => x.HoursWorked).HasPrecision(5, 2);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_TaskAssignment_HoursWorked", "[HoursWorked] IS NULL OR [HoursWorked] >= 0");
            t.HasCheckConstraint("CK_TaskAssignment_MatchScore", "[MatchScore] IS NULL OR ([MatchScore] >= 0 AND [MatchScore] <= 1)");
        });
        builder.HasOne<VolunteerTask>().WithMany().HasForeignKey(x => x.VolunteerTaskId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Volunteer>().WithMany().HasForeignKey(x => x.VolunteerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AiRecommendation>().WithMany().HasForeignKey(x => x.AiRecommendationId).OnDelete(DeleteBehavior.Restrict);
    }
}
