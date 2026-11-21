namespace ReliefHub.Domain.Entities;

public class DonationItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DonationId { get; set; }
    public string Name { get; set; } = "";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "";
}
