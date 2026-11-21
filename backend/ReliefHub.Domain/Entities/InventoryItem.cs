using System.ComponentModel.DataAnnotations.Schema;

namespace ReliefHub.Domain.Entities;

/// <summary>Quantity of one resource type held at one warehouse.</summary>
public class InventoryItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResourceTypeId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? CrisisEventId { get; set; }
    public string? District { get; set; }
    public string? Province { get; set; }
    public decimal QuantityTotal { get; set; }
    public decimal QuantityReserved { get; set; }
    public decimal ReorderLevel { get; set; }
    public DateTime? LastRestockedUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    [NotMapped]
    public decimal QuantityAvailable => QuantityTotal - QuantityReserved;
}
