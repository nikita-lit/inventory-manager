namespace IM.Core.Entities;

// A snapshot: not linked to Product, so a report never changes and never blocks deleting a product.
public class LowStockReportItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public LowStockReport Report { get; set; } = null!;
    public string Sku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public long Stock { get; set; }
    public int MinimumStock { get; set; }
}
