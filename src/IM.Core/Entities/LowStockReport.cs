namespace IM.Core.Entities;

public class LowStockReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<LowStockReportItem> Items { get; set; } = new List<LowStockReportItem>();
}
