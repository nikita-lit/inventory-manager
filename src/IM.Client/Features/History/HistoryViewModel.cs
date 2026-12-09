using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.History;

// Stock movements and orders, with the newest first; one search and date range for both tabs.
public partial class HistoryViewModel( ApiClient api, Action<OrderResponse>? openOrder = null ) : ViewModelBase, IStockPage
{
    public MovementsViewModel Movements { get; } = new( api );
    public OrdersViewModel Orders { get; } = new( api, openOrder );

    // Kept in the view model, so coming back from an order shows the same tab.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsMovementsTab ) )]
    public partial int SelectedTab { get; set; }

    public bool IsMovementsTab => SelectedTab == 0;

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial DateTime? From { get; set; }

    [ObservableProperty]
    public partial DateTime? To { get; set; }

    public Task Load()
    {
        return Task.WhenAll( Movements.LoadCommand.ExecuteAsync( null ), Orders.LoadCommand.ExecuteAsync( null ) );
    }

    partial void OnSearchChanged( string value )
    {
        Movements.Search = value;
        Orders.Search = value;
    }

    partial void OnFromChanged( DateTime? value )
    {
        Movements.From = value;
        Orders.From = value;
        _ = Load();
    }

    partial void OnToChanged( DateTime? value )
    {
        Movements.To = value;
        Orders.To = value;
        _ = Load();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        Search = "";
        From = null;
        To = null;
        Movements.ShowDirectionCommand.Execute( "All" );
    }

    [RelayCommand]
    private Task RefreshAsync()
    {
        return Load();
    }

    // A change means a new movement, and maybe a new order.
    public void ApplyStock( StockChanged change )
    {
        _ = Load();
    }

    public void ReloadStock()
    {
        _ = Load();
    }
}
