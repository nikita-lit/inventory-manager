using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Localization;
using IM.Client.ViewModels;

namespace IM.Client.Features.Suppliers;

// A supplier with its contacts and the products it delivers.
public partial class SupplierDetailsViewModel( ApiClient api, Supplier supplier, Action back, Action<Supplier>? edit,
    Action<Product> openProduct ) : ViewModelBase, IListViewModel, IStockPage
{
    [ObservableProperty]
    public partial Supplier Supplier { get; set; } = supplier;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( ProductCount ), nameof( UnitsInStock ), nameof( StockValue ),
        nameof( LowStockCount ), nameof( HasProducts ), nameof( ShowsNoProducts ) )]
    public partial List<Product> Products { get; set; } = [];

    // Choosing a product opens it.
    [ObservableProperty]
    public partial Product? SelectedProduct { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( ShowsNoProducts ) )]
    public partial bool HasLoaded { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool CanEdit => edit is not null;
    public int ProductCount => Products.Count;
    public long UnitsInStock => Products.Sum( x => Math.Max( x.Stock, 0 ) );
    public decimal StockValue => Products.Sum( x => x.Price * Math.Max( x.Stock, 0 ) );
    public int LowStockCount => Products.Count( x => x.IsBelowMinimum );
    public bool HasProducts => Products.Count > 0;
    public bool ShowsNoProducts => HasLoaded && !HasProducts;

    // shortcut: loads every supplier and product and filters here; add API filters when the catalog grows large.
    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            var suppliers = api.GetSuppliersAsync();
            var products = api.GetProductsAsync();

            // It may have been edited or deleted in the editor opened from here.
            var current = ( await suppliers ).FirstOrDefault( x => x.Id == Supplier.Id );
            if ( current is null )
            {
                Error = UiLanguage.Text( "This supplier no longer exists." );
                Products = [];
                HasLoaded = true;
                return;
            }

            Supplier = current;
            Products = ( await products )
                .Where( x => x.SupplierId == Supplier.Id )
                .OrderBy( x => x.Name, StringComparer.CurrentCultureIgnoreCase )
                .ToList();
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        HasLoaded = true;
    }

    [RelayCommand]
    private void Back()
    {
        back();
    }

    [RelayCommand]
    private void Edit()
    {
        edit?.Invoke( Supplier );
    }

    partial void OnSelectedProductChanged( Product? value )
    {
        if ( value is null )
            return;

        SelectedProduct = null;
        openProduct( value );
    }

    public void ApplyStock( StockChanged change )
    {
        if ( Products.Any( x => x.Id == change.ProductId ) )
            Products = Products.Select( x => x.Id == change.ProductId ? x.WithStock( change.Quantity ) : x ).ToList();
    }

    public void ReloadStock()
    {
        LoadCommand.Execute( null );
    }
}
