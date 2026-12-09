using IM.Client.Localization;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Orders;

public partial class OrderViewModel : ProductFormViewModel
{
    public ObservableCollection<OrderLine> Lines { get; } = [];

    public decimal Total => Lines.Sum( x => x.Total );
    public bool HasLines => Lines.Count > 0;
    public bool HasLowStockLines => Lines.Any( x => x.IsBelowMinimumAfter );
    public bool CanSubmit => HasLines && !IsConfirming;

    // Set by the first click on Create order; the order is sent after the second.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( CanSubmit ) )]
    public partial bool IsConfirming { get; set; }

    public OrderViewModel( ApiClient api ) : base( api )
    {
        Lines.CollectionChanged += ( _, _ ) =>
        {
            OnPropertyChanged( nameof( Total ) );
            OnPropertyChanged( nameof( HasLines ) );
            OnPropertyChanged( nameof( HasLowStockLines ) );
            OnPropertyChanged( nameof( CanSubmit ) );

            // The question was about the old lines.
            IsConfirming = false;
        };
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( Matches ), nameof( HasMatches ) )]
    public partial string Search { get; set; } = "";

    // shortcut: searches the product list the page already loaded; fine for a catalogue of a few hundred products.
    public List<Product> Matches
    {
        get
        {
            var term = Search.Trim();
            IEnumerable<Product> found = Products;
            if ( term.Length > 0 )
            {
                found = found.Where( x => x.Name.Contains( term, StringComparison.CurrentCultureIgnoreCase ) ||
                                          x.Sku.Contains( term, StringComparison.CurrentCultureIgnoreCase ) );
            }

            return found.OrderBy( x => x.Name, StringComparer.CurrentCultureIgnoreCase ).Take( 8 ).ToList();
        }
    }

    public bool HasMatches => Matches.Count > 0;

    protected override void OnPropertyChanged( PropertyChangedEventArgs e )
    {
        base.OnPropertyChanged( e );
        if ( e.PropertyName == nameof( Products ) )
        {
            OnPropertyChanged( nameof( Matches ) );
            OnPropertyChanged( nameof( HasMatches ) );
        }
    }

    [RelayCommand]
    private void AddProduct( Product product )
    {
        ClearMessages();
        ChangeQuantity( product, 1 );
    }

    [RelayCommand]
    private void Increase( OrderLine line )
    {
        ChangeQuantity( line.Product, 1 );
    }

    [RelayCommand]
    private void Decrease( OrderLine line )
    {
        if ( line.Quantity <= 1 )
            Lines.Remove( line );
        else
            ChangeQuantity( line.Product, -1 );
    }

    // The API accepts each product only once per order, so adding it again raises the quantity.
    private void ChangeQuantity( Product product, int change )
    {
        var existing = Lines.FirstOrDefault( x => x.Product.Id == product.Id );
        if ( existing is null )
        {
            Lines.Add( new OrderLine( product, change ) );
            return;
        }

        Lines[Lines.IndexOf( existing )] = existing with { Quantity = existing.Quantity + change };
    }

    [RelayCommand]
    private void RemoveLine( OrderLine line )
    {
        ClearMessages();
        Lines.Remove( line );
    }

    [RelayCommand]
    private void Submit()
    {
        ClearMessages();
        IsConfirming = true;
    }

    [RelayCommand]
    private void CancelSubmit()
    {
        IsConfirming = false;
    }

    [RelayCommand]
    private async Task ConfirmSubmitAsync()
    {
        ClearMessages();
        IsConfirming = false;
        try
        {
            var lines = Lines.Select( x => new OrderLineRequest( x.Product.Id, x.Quantity ) ).ToList();
            var order = await Api.CreateOrderAsync( new OrderRequest( lines ) );

            Lines.Clear();
            Message = UiLanguage.Format( "Order created. Total: {0:N2} €.", order.Total );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        await ReloadProductsAsync();
    }
}
