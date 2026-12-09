using IM.Client.Localization;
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
    public bool CanSubmit => HasAvailableLines && !IsConfirming;
    public string CartSummary => UiLanguage.Format( Lines.Count == 1 ? "Order · {0} line · {1:N2} €" : "Order · {0} lines · {1:N2} €",
        Lines.Count, Total );
    public string LinesSummary
    {
        get
        {
            var units = Lines.Sum( line => line.Quantity );
            if ( Lines.Count == 1 )
                return UiLanguage.Format( "1 product · {0:N0} units", units );
            return UiLanguage.Format( "{0} products · {1:N0} units", Lines.Count, units );
        }
    }

    private bool HasAvailableLines => HasLines && Lines.All( line => !line.IsOverStock );

    // Set by the first click on Create order; the order is sent after the second.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( CanSubmit ) )]
    public partial bool IsConfirming { get; set; }

    public OrderViewModel( ApiClient api ) : base( api )
    {
        Lines.CollectionChanged += ( _, _ ) =>
        {
            OnPropertyChanged( nameof( Total ) );
            OnPropertyChanged( nameof( CartSummary ) );
            OnPropertyChanged( nameof( LinesSummary ) );
            OnPropertyChanged( nameof( HasLines ) );
            OnPropertyChanged( nameof( HasLowStockLines ) );
            OnPropertyChanged( nameof( CanSubmit ) );

            // The question was about the old lines.
            IsConfirming = false;
        };
    }

    protected override void OnPropertyChanged( PropertyChangedEventArgs e )
    {
        base.OnPropertyChanged( e );
        if ( e.PropertyName == nameof( Products ) )
        {
            for ( var i = 0; i < Lines.Count; i++ )
            {
                var line = Lines[i];
                var product = Products.FirstOrDefault( item => item.Id == line.Product.Id ) ?? line.Product.WithStock( 0 );
                if ( product != line.Product )
                    Lines[i] = line with { Product = product };
            }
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
        if ( !CanSubmit )
            return;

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
        if ( !IsConfirming || !HasAvailableLines )
            return;

        ClearMessages();
        IsConfirming = false;
        try
        {
            var lines = Lines.Select( x => new OrderLineRequest( x.Product.Id, x.Quantity ) ).ToList();
            var order = await Api.CreateOrderAsync( new OrderRequest( lines ) );

            Lines.Clear();
            Toasts.Show( new Toast( UiLanguage.Format( "Order {0} created", order.Number ),
                HistorySearch: order.Number, HistoryTab: 1, Detail: UiLanguage.Format( "Total {0:N2} €", order.Total ) ) );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        await ReloadProductsAsync();
    }
}
