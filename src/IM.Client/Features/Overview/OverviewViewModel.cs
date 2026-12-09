using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Localization;
using IM.Client.ViewModels;

namespace IM.Client.Features.Overview;

// One day in the sales chart; Height is the bar height in pixels.
public record SalesBar( DateOnly Date, decimal Total, double Height, long Quantity )
{
    public string Tip => UiLanguage.Format( "{0:dd.MM}: {1:N2} € · {2:N0} units", Date, Total, Quantity );
}

// The first page after logging in, like the dashboards of Zoho Inventory and inFlow.
public partial class OverviewViewModel( ApiClient api, Action<Product> openProduct, Action showHistory ) : ViewModelBase, IStockPage
{
    private const double ChartHeight = 152;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( ProductCount ), nameof( InventoryValue ), nameof( LowStockCount ),
        nameof( OutOfStockCount ), nameof( LowStock ), nameof( HasLowStock ) )]
    public partial List<Product> Products { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasRecentOrders ) )]
    public partial List<OrderResponse> RecentOrders { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasRecentMovements ) )]
    public partial List<StockMovementInfo> RecentMovements { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( SalesTotal ), nameof( SalesQuantity ), nameof( FirstSaleDate ), nameof( LastSaleDate ) )]
    public partial List<SalesBar> Sales { get; set; } = [];

    [ObservableProperty]
    public partial SalesBar? SelectedSale { get; set; }

    protected override void OnPropertyChanged( PropertyChangedEventArgs e )
    {
        var date = SelectedSale?.Date;
        base.OnPropertyChanged( e );
        if ( e.PropertyName == nameof( Sales ) )
            SelectedSale = Sales.FirstOrDefault( bar => bar.Date == date ) ?? Sales.LastOrDefault();
    }

    [ObservableProperty]
    public partial string? Error { get; set; }

    // False until the first answer, so no zeros or "all fine" messages show while loading.
    [ObservableProperty]
    public partial bool HasLoaded { get; set; }

    public bool ShowsSales => api.IsAdmin;
    public int ProductCount => Products.Count;
    public decimal InventoryValue => Products.Sum( x => x.Price * Math.Max( x.Stock, 0 ) );
    public int LowStockCount => Products.Count( x => x.IsBelowMinimum );
    public int OutOfStockCount => Products.Count( x => x.IsOutOfStock );
    public decimal SalesTotal => Sales.Sum( x => x.Total );
    public long SalesQuantity => Sales.Sum( x => x.Quantity );
    public DateOnly? FirstSaleDate => Sales.FirstOrDefault()?.Date;
    public DateOnly? LastSaleDate => Sales.LastOrDefault()?.Date;

    // The products furthest below their minimum come first.
    public List<Product> LowStock => Products
        .Where( x => x.IsBelowMinimum )
        .OrderBy( x => (double)x.Stock / Math.Max( x.MinimumStock, 1 ) )
        .Take( 6 )
        .ToList();

    public bool HasLowStock => LowStock.Count > 0;
    public bool HasRecentOrders => RecentOrders.Count > 0;
    public bool HasRecentMovements => RecentMovements.Count > 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            // Started together, so the page waits for one round trip instead of four.
            var products = api.GetProductsAsync();
            var orders = api.GetOrdersAsync( take: 5 );
            var movements = api.GetMovementsAsync( take: 6 );
            Task<List<DailySales>>? sales = null;
            if ( ShowsSales )
                sales = api.GetDailySalesAsync( 30 );

            Products = await products;
            RecentOrders = await orders;
            RecentMovements = await movements;
            if ( sales is not null )
                ShowSales( await sales );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        HasLoaded = true;
    }

    [RelayCommand]
    private void Open( Product product )
    {
        openProduct( product );
    }

    [RelayCommand]
    private void OpenOrders()
    {
        showHistory();
    }

    [RelayCommand]
    private void OpenMovement( StockMovementInfo movement )
    {
        var product = Products.FirstOrDefault( x => x.Id == movement.ProductId );
        if ( product is not null )
            openProduct( product );
    }

    partial void OnProductsChanged( List<Product> value )
    {
        HasLoaded = true;
    }

    public void ApplyStock( StockChanged change )
    {
        LoadCommand.Execute( null );
    }

    public void ReloadStock()
    {
        LoadCommand.Execute( null );
    }

    private void ShowSales( List<DailySales> days )
    {
        var highest = days.Count == 0 ? 0 : days.Max( x => x.Total );
        var bars = new List<SalesBar>();
        foreach ( var day in days )
        {
            var height = highest > 0 ? Math.Max( 2, (double)( day.Total / highest ) * ChartHeight ) : 2;
            bars.Add( new SalesBar( day.Date, day.Total, height, day.Quantity ) );
        }

        Sales = bars;
    }
}
