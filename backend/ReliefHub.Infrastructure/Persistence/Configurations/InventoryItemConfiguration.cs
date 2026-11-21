using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Persistence.Configurations;

public sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
{
    public void Configure(EntityTypeBuilder<InventoryItem> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ResourceTypeId, x.WarehouseId }).IsUnique();
        builder.HasIndex(x => x.WarehouseId);
        builder.HasIndex(x => x.CrisisEventId);
        builder.Property(x => x.QuantityTotal).HasPrecision(18, 2);
        builder.Property(x => x.QuantityReserved).HasPrecision(18, 2);
        builder.Property(x => x.ReorderLevel).HasPrecision(18, 2);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.District).HasMaxLength(100);
        builder.Property(x => x.Province).HasMaxLength(100);
        builder.ToTable(t => t.HasCheckConstraint("CK_InventoryItem_QuantityReserved", "[QuantityReserved] >= 0 AND [QuantityReserved] <= [QuantityTotal]"));
        builder.HasOne<ResourceType>().WithMany().HasForeignKey(x => x.ResourceTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId).OnDelete(DeleteBehavior.Restrict);
    }
}
