using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Reports;

public partial class LowStockReportsViewModel( ApiClient api ) : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsEmpty ) )]
    public partial List<LowStockReportSummary>? Reports { get; set; }

    [ObservableProperty]
    public partial LowStockReportSummary? SelectedReport { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsReportEmpty ) )]
    public partial LowStockReport? Report { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool IsEmpty => Reports?.Count == 0;
    public bool IsReportEmpty => Report?.Items.Count == 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            Reports = await api.GetLowStockReportsAsync();
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }

    async partial void OnSelectedReportChanged( LowStockReportSummary? value )
    {
        Report = null;
        if ( value is null )
            return;

        Error = null;
        try
        {
            var report = await api.GetLowStockReportAsync( value.Id );

            // The user may have chosen another report meanwhile.
            if ( SelectedReport == value )
                Report = report;
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }
}
