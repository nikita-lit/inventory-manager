using IM.Client.Localization;
using System.Collections.ObjectModel;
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

    [RelayCommand]
    private void AddLine()
    {
        if ( !ValidateSelection() )
            return;

        var line = new OrderLine( SelectedProduct!, (int)Quantity! );
        var existing = Lines.FirstOrDefault( x => x.Product.Id == line.Product.Id );

        // The API accepts each product only once per order.
        if ( existing is null )
            Lines.Add( line );
        else
            Lines[Lines.IndexOf( existing )] = line with { Quantity = existing.Quantity + line.Quantity };

        SelectedProduct = null;
        Quantity = 1;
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
