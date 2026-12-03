using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Reports;

public class ReportsViewModel( ApiClient api ) : ViewModelBase
{
    public SalesReportViewModel Sales { get; } = new( api );
    public LowStockReportsViewModel LowStock { get; } = new( api );
}
