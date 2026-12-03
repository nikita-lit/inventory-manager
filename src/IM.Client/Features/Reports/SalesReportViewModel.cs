using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Reports;

public partial class SalesReportViewModel( ApiClient api ) : ViewModelBase
{
    private static readonly Category AllCategories = new( null, "All categories" );

    public ObservableCollection<Category> Categories { get; } = [AllCategories];

    // The current month until today.
    [ObservableProperty]
    public partial DateTime? From { get; set; } = new DateTime( DateTime.Today.Year, DateTime.Today.Month, 1 );

    [ObservableProperty]
    public partial DateTime? To { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial Category? SelectedCategory { get; set; } = AllCategories;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsEmpty ) )]
    public partial SalesReport? Report { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool IsEmpty => Report?.Quantity == 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        if ( From is null || To is null )
        {
            Error = "Choose both dates.";
            return;
        }

        try
        {
            if ( Categories.Count == 1 )
            {
                foreach ( var category in await api.GetCategoriesAsync() )
                    Categories.Add( category );
            }

            Report = await api.GetSalesReportAsync( DateOnly.FromDateTime( From.Value ),
                DateOnly.FromDateTime( To.Value ), SelectedCategory?.Id );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }
}
