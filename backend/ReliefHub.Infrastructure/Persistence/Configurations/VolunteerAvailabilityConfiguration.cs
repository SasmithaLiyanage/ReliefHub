using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class VolunteerAvailabilityConfiguration : IEntityTypeConfiguration<VolunteerAvailability>
{
    public void Configure(EntityTypeBuilder<VolunteerAvailability> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.VolunteerId);
        builder.HasIndex(x => new { x.VolunteerId, x.DayOfWeek });
        builder.ToTable(t => t.HasCheckConstraint("CK_VolunteerAvailability_EndTime", "[EndTime] > [StartTime]"));
        builder.HasOne<Volunteer>().WithMany().HasForeignKey(x => x.VolunteerId).OnDelete(DeleteBehavior.Cascade);
    }
}
