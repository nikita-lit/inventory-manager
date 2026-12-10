using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Reports;

public partial class LowStockReportsViewModel( ApiClient api ) : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsEmpty ), nameof( HasReports ) )]
    public partial List<LowStockReportSummary>? Reports { get; set; }

    [ObservableProperty]
    public partial LowStockReportSummary? SelectedReport { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsReportEmpty ) )]
    [NotifyPropertyChangedFor( nameof( HasReportItems ) )]
    public partial LowStockReport? Report { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool IsEmpty => Reports?.Count == 0;
    public bool HasReports => Reports?.Count > 0;
    public bool IsReportEmpty => Report?.Items.Count == 0;
    public bool HasReportItems => Report?.Items.Count > 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var reports = await api.GetLowStockReportsAsync();
            if ( Reports?.SequenceEqual( reports ) != true )
                Reports = reports;
            Error = null;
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
