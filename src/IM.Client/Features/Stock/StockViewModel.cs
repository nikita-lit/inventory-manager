using IM.Client.Localization;
using System.ComponentModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Stock;

public partial class StockViewModel( ApiClient api ) : ProductFormViewModel( api )
{
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsIncoming ) )]
    public partial string Direction { get; set; } = "Incoming";

    [ObservableProperty]
    public partial string Reason { get; set; } = "";

    // The stock the product would have after this movement, or null while nothing valid is chosen.
    public long? StockAfter
    {
        get
        {
            if ( SelectedProduct is null || Quantity is null || Quantity < 1 || Quantity > 1_000_000 ||
                 Quantity != decimal.Truncate( Quantity.Value ) )
                return null;

            var change = (long)Quantity;
            if ( Direction == "Outgoing" )
                change = -change;

            return SelectedProduct.Stock + change;
        }
    }

    // Set by the first click on Save when the stock would drop below the minimum.
    [ObservableProperty]
    public partial bool IsConfirmingLowStock { get; set; }

    public bool HasPreview => StockAfter is not null;
    public bool IsIncoming => Direction == "Incoming";
    public long? StockChange => StockAfter - SelectedProduct?.Stock;
    public bool IsNotEnoughStock => StockAfter < 0;
    public bool IsBelowMinimumAfter => StockAfter >= 0 && StockAfter < SelectedProduct?.MinimumStock;
    public bool CanSave => HasPreview && !IsNotEnoughStock;

    protected override void OnPropertyChanged( PropertyChangedEventArgs e )
    {
        base.OnPropertyChanged( e );
        if ( e.PropertyName is nameof( SelectedProduct ) or nameof( Quantity ) or nameof( Direction ) )
        {
            OnPropertyChanged( nameof( StockAfter ) );
            OnPropertyChanged( nameof( HasPreview ) );
            OnPropertyChanged( nameof( StockChange ) );
            OnPropertyChanged( nameof( IsNotEnoughStock ) );
            OnPropertyChanged( nameof( IsBelowMinimumAfter ) );
            OnPropertyChanged( nameof( CanSave ) );

            // The question was about the old values.
            IsConfirmingLowStock = false;
        }
    }

    [RelayCommand]
    private void SetDirection( string direction ) => Direction = direction;

    [RelayCommand]
    private async Task SaveAsync()
    {
        if ( !ValidateSelection() || !CanSave )
            return;

        if ( Direction == "Outgoing" && IsBelowMinimumAfter && !IsConfirmingLowStock )
        {
            IsConfirmingLowStock = true;
            return;
        }

        IsConfirmingLowStock = false;

        var product = SelectedProduct!;
        try
        {
            var request = new StockMovementRequest( product.Id, Direction, (int)Quantity!, Reason.Trim() );
            var movement = await Api.CreateMovementAsync( request );

            Toasts.ShowMovement( product.Sku, product.Name, Direction, (int)Quantity!, movement.Stock );

            // Empty, so the form does not preview a second movement that nobody has asked for.
            Quantity = null;
            Reason = "";
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        await ReloadProductsAsync();
    }

    [RelayCommand]
    private void CancelLowStock()
    {
        IsConfirmingLowStock = false;
    }
}
