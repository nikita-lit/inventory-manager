using IM.Client.Localization;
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
    public DateTime EarliestDate { get; } = new( 2000, 1, 1 );
    public DateTime LatestDate { get; } = new( 2100, 12, 31 );

    // The current month until today.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( EarliestEnd ) )]
    public partial DateTime? From { get; set; } = new DateTime( DateTime.Today.Year, DateTime.Today.Month, 1 );

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( LatestStart ) )]
    public partial DateTime? To { get; set; } = DateTime.Today;

    [ObservableProperty]
    public partial Category? SelectedCategory { get; set; } = AllCategories;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsEmpty ) )]
    public partial SalesReport? Report { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [ObservableProperty]
    public partial string? DateInputError { get; set; }

    public DateTime EarliestEnd => From is { } from && IsAllowedDate( from ) ? from.Date : EarliestDate;
    public DateTime LatestStart => To is { } to && IsAllowedDate( to ) ? to.Date : LatestDate;
    public bool IsEmpty => Report?.Quantity == 0;

    partial void OnFromChanged( DateTime? value ) => DateInputError = null;
    partial void OnToChanged( DateTime? value ) => DateInputError = null;

    private bool IsAllowedDate( DateTime value ) => value.Date >= EarliestDate && value.Date <= LatestDate;

    [RelayCommand]
    private async Task LoadAsync()
    {
        if ( From is not { } from || To is not { } to )
        {
            Error = UiLanguage.Text( "Choose both dates." );
            return;
        }
        if ( !IsAllowedDate( from ) || !IsAllowedDate( to ) )
        {
            Error = UiLanguage.Text( "Choose dates between 01.01.2000 and 31.12.2100." );
            return;
        }
        if ( from.Date > to.Date )
        {
            Error = UiLanguage.Text( "The start date must be on or before the end date." );
            return;
        }

        try
        {
            if ( Categories.Count == 1 )
            {
                foreach ( var category in await api.GetCategoriesAsync() )
                    Categories.Add( category );
            }

            Report = await api.GetSalesReportAsync( DateOnly.FromDateTime( from ),
                DateOnly.FromDateTime( to ), SelectedCategory?.Id );
            Error = null;
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }
}
