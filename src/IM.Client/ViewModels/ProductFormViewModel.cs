using IM.Client.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;

namespace IM.Client.ViewModels;

// Base of the pages where the user picks a product and a quantity.
public abstract partial class ProductFormViewModel( ApiClient api ) : ViewModelBase, IStockPage
{
    private static readonly Category AllCategories = new( null, "All categories" );

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( Matches ), nameof( HasMatches ) )]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial Category[] Categories { get; private set; } = [AllCategories];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( Matches ), nameof( HasMatches ) )]
    public partial Category? SelectedCategory { get; set; } = AllCategories;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( Matches ), nameof( HasMatches ) )]
    [NotifyPropertyChangedFor( nameof( ShowsAllStock ), nameof( ShowsAvailableStock ), nameof( ShowsLowStock ), nameof( ShowsOutOfStock ) )]
    public partial string StockFilter { get; set; } = "All";

    public bool ShowsAllStock => StockFilter == "All";
    public bool ShowsAvailableStock => StockFilter == "In";
    public bool ShowsLowStock => StockFilter == "Low";
    public bool ShowsOutOfStock => StockFilter == "Out";

    public IEnumerable<Product> Matches
    {
        get
        {
            var term = Search.Trim();
            var category = SelectedCategory?.Id;
            return Products.Where( product =>
                (category is null || product.CategoryId == category) &&
                (product.Name.Contains( term, StringComparison.CurrentCultureIgnoreCase ) ||
                 product.Sku.Contains( term, StringComparison.CurrentCultureIgnoreCase )) )
                .Where( product => StockFilter switch
                {
                    "In" => !product.IsOutOfStock,
                    "Low" => product.IsBelowMinimum,
                    "Out" => product.IsOutOfStock,
                    _ => true
                } )
                .OrderBy( product => product.Name, StringComparer.CurrentCultureIgnoreCase );
        }
    }

    public bool HasMatches => Matches.Any();

    protected ApiClient Api { get; } = api;

    [ObservableProperty]
    public partial List<Product> Products { get; set; } = [];

    [ObservableProperty]
    public partial Product? SelectedProduct { get; set; }

    // Null while the field is empty.
    [ObservableProperty]
    public partial decimal? Quantity { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasNotice ) )]
    public partial string? Error { get; set; }

    public bool HasNotice => Error is not null;

    partial void OnProductsChanged( List<Product> value )
    {
        Category[] categories = [AllCategories, ..value.DistinctBy( product => product.CategoryId )
            .OrderBy( product => product.CategoryName, StringComparer.CurrentCultureIgnoreCase )
            .Select( product => new Category( product.CategoryId, product.CategoryName ) )];
        if ( !categories.SequenceEqual( Categories ) )
        {
            var previous = SelectedCategory?.Id;
            Categories = categories;
            SelectedCategory = categories.FirstOrDefault( category => category.Id == previous ) ?? AllCategories;
        }
        OnPropertyChanged( nameof( Matches ) );
        OnPropertyChanged( nameof( HasMatches ) );
    }

    [RelayCommand]
    private void FilterStock( string stock ) => StockFilter = stock;

    [RelayCommand]
    private async Task LoadAsync()
    {
        ClearMessages();
        await ReloadProductsAsync();
    }

    public void ApplyStock( StockChanged change )
    {
        var products = new List<Product>();
        foreach ( var product in Products )
        {
            if ( product.Id == change.ProductId )
                products.Add( product.WithStock( change.Quantity ) );
            else
                products.Add( product );
        }

        Show( products );
    }

    public void ReloadStock()
    {
        _ = ReloadProductsAsync();
    }

    protected async Task ReloadProductsAsync()
    {
        try
        {
            Show( await Api.GetProductsAsync() );
        }
        catch ( ApiException e )
        {
            // Do not hide the error of the action that caused the reload.
            Error ??= e.Message;
        }
    }

    // Keeps the chosen product selected with its new values.
    private void Show( List<Product> products )
    {
        var selectedId = SelectedProduct?.Id;
        Products = products;
        SelectedProduct = products.FirstOrDefault( x => x.Id == selectedId );
    }

    [RelayCommand]
    protected void ClearMessages()
    {
        Error = null;
    }

    protected bool ValidateSelection()
    {
        ClearMessages();

        if ( SelectedProduct is null )
            Error = UiLanguage.Text( "Choose a product." );
        else if ( Quantity is null || Quantity != decimal.Truncate( Quantity.Value ) )
            Error = UiLanguage.Text( "Enter a whole quantity." );

        return Error is null;
    }
}
