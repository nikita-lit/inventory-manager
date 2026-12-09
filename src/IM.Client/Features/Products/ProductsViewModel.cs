using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Products;

public partial class ProductsViewModel( ApiClient api, Action<Product?>? edit, Action<Product>? open = null )
    : ListViewModel<Product>( edit ), IStockPage
{
    private static readonly Category AllCategories = new( null, "All categories" );

    public ObservableCollection<Category> Categories { get; } = [AllCategories];

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial Category? SelectedCategory { get; set; } = AllCategories;

    // "All", "In", "Low" or "Out": a quick filter on the loaded list, so it needs no new request.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsAllShown ), nameof( IsInShown ), nameof( IsLowShown ), nameof( IsOutShown ) )]
    public partial string StockFilter { get; set; } = "All";

    // "Name", "Price" or "Stock".
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( NameSortMark ), nameof( PriceSortMark ), nameof( StockSortMark ) )]
    public partial string SortColumn { get; set; } = "Name";

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( NameSortMark ), nameof( PriceSortMark ), nameof( StockSortMark ) )]
    public partial bool IsSortDescending { get; set; }
    public bool IsAllShown => StockFilter == "All";
    public bool IsInShown => StockFilter == "In";
    public bool IsLowShown => StockFilter == "Low";
    public bool IsOutShown => StockFilter == "Out";

    public string NameSortMark => SortMark( "Name" );
    public string PriceSortMark => SortMark( "Price" );
    public string StockSortMark => SortMark( "Stock" );

    // The summary covers everything that matches the search and category, on every page.
    public int VisibleProducts => Loaded.Count;
    public long UnitsInStock => Loaded.Sum( product => product.Stock );
    public int LowStockCount => Loaded.Count( product => product.IsBelowMinimum );
    public decimal InventoryValue => Loaded.Sum( product => product.Price * Math.Max( product.Stock, 0 ) );

    partial void OnSearchChanged( string value )
    {
        LoadCommand.Execute( null );
    }

    partial void OnSelectedCategoryChanged( Category? value )
    {
        LoadCommand.Execute( null );
    }

    public override bool IsClickable => open is not null;

    protected override void Choose( Product item )
    {
        open?.Invoke( item );
    }

    [RelayCommand]
    private void ShowStock( string filter )
    {
        StockFilter = filter;
        Refresh();
    }

    [RelayCommand]
    private void Sort( string column )
    {
        if ( SortColumn == column )
            IsSortDescending = !IsSortDescending;
        else
        {
            SortColumn = column;
            IsSortDescending = false;
        }

        Refresh();
    }

    public PdfTable CreateReport()
    {
        return new PdfTable( "Products",
            [new( "SKU", 88 ), new( "Product", 184 ), new( "Category", 126 ), new( "Supplier", 126 ),
                new( "Price (€)", 92, true ), new( "Stock", 78, true ), new( "Minimum", 75, true )],
            Present( Loaded ).Select( x => new[]
            {
                x.Sku, x.Name, x.CategoryName, x.SupplierName, x.Price.ToString( "N2" ), x.Stock.ToString( "N0" ),
                x.MinimumStock.ToString( "N0" )
            } ).ToArray() );
    }

    protected override IEnumerable<Product> Present( List<Product> items )
    {
        IEnumerable<Product> shown = items;
        if ( StockFilter == "In" )
            shown = shown.Where( product => !product.IsOutOfStock );
        if ( StockFilter == "Low" )
            shown = shown.Where( product => product.IsBelowMinimum );
        if ( StockFilter == "Out" )
            shown = shown.Where( product => product.IsOutOfStock );

        shown = SortColumn switch
        {
            "Price" => shown.OrderBy( product => product.Price ),
            "Stock" => shown.OrderBy( product => product.Stock ),
            _ => shown.OrderBy( product => product.Name, StringComparer.CurrentCultureIgnoreCase )
        };
        if ( IsSortDescending )
            shown = shown.Reverse();

        return shown;
    }

    protected override void OnPropertyChanged( System.ComponentModel.PropertyChangedEventArgs e )
    {
        base.OnPropertyChanged( e );
        if ( e.PropertyName == nameof( Items ) )
        {
            OnPropertyChanged( nameof( VisibleProducts ) );
            OnPropertyChanged( nameof( UnitsInStock ) );
            OnPropertyChanged( nameof( LowStockCount ) );
            OnPropertyChanged( nameof( InventoryValue ) );
        }
    }

    public void ApplyStock( StockChanged change )
    {
        for ( var i = 0; i < Loaded.Count; i++ )
        {
            if ( Loaded[i].Id == change.ProductId )
                Loaded[i] = Loaded[i].WithStock( change.Quantity );
        }

        // Updates the visible rows in place, so the list keeps its scroll position.
        for ( var i = 0; i < Items.Count; i++ )
        {
            if ( Items[i].Id == change.ProductId )
                Items[i] = Items[i].WithStock( change.Quantity );
        }

        OnPropertyChanged( nameof( Items ) );
    }

    public void ReloadStock()
    {
        LoadCommand.Execute( null );
    }

    protected override async Task<List<Product>> FetchAsync()
    {
        if ( Categories.Count == 1 )
            await LoadCategoriesAsync();

        return await api.GetProductsAsync( SelectedCategory?.Id, Search );
    }

    private string SortMark( string column )
    {
        if ( SortColumn != column )
            return "";

        if ( IsSortDescending )
            return " ↓";

        return " ↑";
    }

    private async Task LoadCategoriesAsync()
    {
        var categories = await api.GetCategoriesAsync();

        // A parallel search may have filled the list while this one was waiting.
        if ( Categories.Count > 1 )
            return;

        foreach ( var category in categories )
            Categories.Add( category );
    }
}
