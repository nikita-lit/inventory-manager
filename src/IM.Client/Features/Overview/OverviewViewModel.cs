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

// One day in the sales chart; Height is the bar height in pixels, Label the date shown under every seventh bar.
public record SalesBar( DateOnly Date, decimal Total, double Height, long Quantity, int Orders = 0, string Label = "" )
{
    public string Tip
    {
        get
        {
            var orders = UiLanguage.Format( "{0} orders", Orders );
            if ( Orders == 1 )
                orders = UiLanguage.Text( "1 order" );

            return UiLanguage.Format( "{0:ddd dd.MM}: {1:N2} € | {2:N0} units | {3}", Date, Total, Quantity, orders );
        }
    }
}

// A best seller of the last 30 days; Share is its revenue compared to the best one, for the bar.
public record TopProduct( Guid ProductId, string Name, long Quantity, decimal Total, double Share );

// The first page after logging in: a summary of sales, best sellers, what needs action and the latest orders.
// The full lists live in History and Products. openHistory takes the tab to show: 0 for movements, 1 for orders.
public partial class OverviewViewModel( ApiClient api, Action<Product> openProduct, Action<int> openHistory,
    Action<OrderResponse> openOrder, Action showLowStock, Action openReports ) : ViewModelBase, IStockPage
{
    private const double ChartHeight = 200;

    private List<OrderResponse> _orders = [];

    // The 30 days before the chart, to show whether sales went up or down.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasSalesChange ), nameof( IsSalesUp ), nameof( SalesChangeText ) )]
    public partial decimal PreviousSalesTotal { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( AverageOrder ) )]
    public partial int OrderCount { get; set; }

    public decimal AverageOrder => OrderCount == 0 ? 0 : _orders.Sum( x => x.Total ) / OrderCount;
    public bool HasSalesChange => PreviousSalesTotal > 0;
    public bool IsSalesUp => SalesTotal >= PreviousSalesTotal;

    public string SalesChangeText
    {
        get
        {
            if ( PreviousSalesTotal <= 0 )
                return "";

            var change = ( SalesTotal - PreviousSalesTotal ) / PreviousSalesTotal;
            return UiLanguage.Format( "{0:+0.0%;−0.0%;0.0%} vs previous 30 days", change );
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( ProductCount ), nameof( UnitsInStock ), nameof( InventoryValue ), nameof( LowStockCount ),
        nameof( OutOfStockCount ), nameof( LowStock ), nameof( HasLowStock ) )]
    public partial List<Product> Products { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasRecentOrders ) )]
    public partial List<OrderResponse> RecentOrders { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasTopProducts ) )]
    public partial List<TopProduct> TopProducts { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( SalesTotal ), nameof( SalesQuantity ), nameof( FirstSaleDate ), nameof( LastSaleDate ),
        nameof( HighestDay ), nameof( HalfDay ), nameof( HasSalesChange ), nameof( IsSalesUp ), nameof( SalesChangeText ) )]
    public partial List<SalesBar> Sales { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( SaleCaption ) )]
    public partial SalesBar? SelectedSale { get; set; }

    // Says which day the caption describes, because it starts on the best day.
    public string SaleCaption
    {
        get
        {
            if ( SelectedSale is null )
                return "";
            if ( SelectedSale == BestDay() && SelectedSale.Total > 0 )
                return UiLanguage.Format( "Best day: {0}", SelectedSale.Tip );

            return SelectedSale.Tip;
        }
    }

    // The top of the chart scale.
    public decimal HighestDay => Sales.Count == 0 ? 0 : Sales.Max( x => x.Total );
    public decimal HalfDay => HighestDay / 2;

    protected override void OnPropertyChanged( PropertyChangedEventArgs e )
    {
        var date = SelectedSale?.Date;
        base.OnPropertyChanged( e );
        if ( e.PropertyName == nameof( Sales ) )
            SelectedSale = Sales.FirstOrDefault( bar => bar.Date == date ) ?? BestDay();
    }

    [ObservableProperty]
    public partial string? Error { get; set; }

    // False until the first answer, so no zeros or "all fine" messages show while loading.
    [ObservableProperty]
    public partial bool HasLoaded { get; set; }

    public bool ShowsSales => api.IsAdmin;
    public int ProductCount => Products.Count;
    public long UnitsInStock => Products.Sum( x => Math.Max( x.Stock, 0 ) );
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
        .Take( 5 )
        .ToList();

    public bool HasLowStock => LowStock.Count > 0;
    public bool HasRecentOrders => RecentOrders.Count > 0;
    public bool HasTopProducts => TopProducts.Count > 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            // Started together, so the page waits for one round trip instead of three.
            var products = api.GetProductsAsync();
            var orders = api.GetOrdersAsync( take: 500, from: DateTime.Today.AddDays( -29 ) );
            Task<List<DailySales>>? sales = null;
            if ( ShowsSales )
                sales = api.GetDailySalesAsync( 60 );

            Products = await products;
            ShowOrders( await orders );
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
        openHistory( 1 );
    }

    [RelayCommand]
    private void OpenOrder( OrderResponse order )
    {
        openOrder( order );
    }

    [RelayCommand]
    private void OpenReports()
    {
        openReports();
    }

    [RelayCommand]
    private void ShowLowStock()
    {
        showLowStock();
    }

    // A best seller may have been deleted since it was sold; then there is nothing to open.
    [RelayCommand]
    private void OpenTopProduct( TopProduct top )
    {
        var product = Products.FirstOrDefault( x => x.Id == top.ProductId );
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

    // The caption starts on the best day, not on a today that may have no sales yet.
    private SalesBar? BestDay()
    {
        var best = Sales.MaxBy( bar => bar.Total );
        if ( best is null || best.Total == 0 )
            return Sales.LastOrDefault();

        return best;
    }

    // shortcut: best sellers from at most 500 orders of the last 30 days; move to a report endpoint if that is not enough.
    private void ShowOrders( List<OrderResponse> orders )
    {
        _orders = orders;
        OrderCount = orders.Count;
        RecentOrders = orders.Take( 5 ).ToList();
        var sold = orders
            .SelectMany( order => order.Lines )
            .GroupBy( line => line.ProductId )
            .Select( group => new { group.Key, group.First().ProductName, Quantity = group.Sum( x => (long)x.Quantity ), Total = group.Sum( x => x.Total ) } )
            .OrderByDescending( x => x.Total )
            .Take( 5 )
            .ToList();

        var best = sold.Count == 0 ? 0 : sold[0].Total;
        TopProducts = sold
            .Select( x => new TopProduct( x.Key, x.ProductName, x.Quantity, x.Total, best > 0 ? (double)( x.Total / best ) : 0 ) )
            .ToList();
    }

    // The API sends 60 days: the first 30 are only the comparison, the last 30 are drawn.
    private void ShowSales( List<DailySales> days )
    {
        var shown = days.TakeLast( 30 ).ToList();
        PreviousSalesTotal = days.SkipLast( 30 ).Sum( x => x.Total );
        var ordersPerDay = _orders
            .GroupBy( x => DateOnly.FromDateTime( x.CreatedAt.LocalDateTime ) )
            .ToDictionary( x => x.Key, x => x.Count() );

        var highest = shown.Count == 0 ? 0 : shown.Max( x => x.Total );
        var bars = new List<SalesBar>();
        for ( var i = 0; i < shown.Count; i++ )
        {
            var day = shown[i];
            var height = highest > 0 ? Math.Max( 2, (double)( day.Total / highest ) * ChartHeight ) : 2;
            var label = "";
            if ( ( shown.Count - 1 - i ) % 7 == 0 )
                label = day.Date.ToString( "dd MMM" );

            bars.Add( new SalesBar( day.Date, day.Total, height, day.Quantity, ordersPerDay.GetValueOrDefault( day.Date ), label ) );
        }

        Sales = bars;
    }
}
