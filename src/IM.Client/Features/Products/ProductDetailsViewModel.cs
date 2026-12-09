using IM.Client.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Products;

// A row of the product's stock history: the movement and the stock it left behind.
public record MovementRow( StockMovementInfo Movement, long StockAfter );

// One product with its stock, history and quick actions, like the product page of Shopify or inFlow.
// showHistory opens the history searched for a SKU; the service account has no history page.
public partial class ProductDetailsViewModel( ApiClient api, Product product, Action back, Action<Product>? edit,
    Action<string>? showHistory = null )
    : ViewModelBase, IListViewModel, IStockPage
{
    // The card shows only the latest movements, so it never stretches the page; View all opens the rest.
    private const int RecentCount = 8;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( StockValue ), nameof( RecentMovements ) )]
    public partial Product Product { get; set; } = product;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( SoldRecently ), nameof( HasHistory ), nameof( ShowsNoHistory ), nameof( RecentMovements ) )]
    public partial List<StockMovementInfo> Movements { get; set; } = [];

    // Newest first: each movement left the stock that the newer ones started from.
    public List<MovementRow> RecentMovements
    {
        get
        {
            var rows = new List<MovementRow>();
            var after = Product.Stock;
            foreach ( var movement in Movements.Take( RecentCount ) )
            {
                rows.Add( new MovementRow( movement, after ) );
                if ( movement.IsIncoming )
                    after -= movement.Quantity;
                else
                    after += movement.Quantity;
            }

            return rows;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( ShowsNoHistory ) )]
    public partial bool HasLoadedHistory { get; set; }

    [ObservableProperty]
    public partial decimal? Quantity { get; set; } = 1;

    // Set by the first click on Remove stock when the stock would drop below the minimum.
    [ObservableProperty]
    public partial bool IsConfirmingRemoval { get; set; }

    [ObservableProperty]
    public partial string Reason { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool CanEdit => edit is not null;
    public bool CanShowHistory => showHistory is not null;
    public bool CanMoveStock => api.IsStaff;
    public decimal StockValue => Product.Price * Math.Max( Product.Stock, 0 );
    public long SoldRecently => Movements.Where( x => x.OrderId is not null ).Sum( x => (long)x.Quantity );
    public bool HasHistory => Movements.Count > 0;
    public bool ShowsNoHistory => HasLoadedHistory && !HasHistory;

    partial void OnMovementsChanged( List<StockMovementInfo> value )
    {
        HasLoadedHistory = true;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            Product = await api.GetProductAsync( Product.Id );
            Movements = await api.GetMovementsAsync( Product.Id, 100 );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }

    [RelayCommand]
    private void Back()
    {
        back();
    }

    [RelayCommand]
    private void ShowHistory()
    {
        showHistory?.Invoke( Product.Sku );
    }

    [RelayCommand]
    private void Edit()
    {
        edit?.Invoke( Product );
    }

    [RelayCommand]
    private Task ReceiveAsync()
    {
        return MoveAsync( "Incoming" );
    }

    [RelayCommand]
    private Task RemoveAsync()
    {
        var after = Product.Stock - Quantity;
        if ( after >= 0 && after < Product.MinimumStock && !IsConfirmingRemoval )
        {
            Error = null;
            IsConfirmingRemoval = true;
            return Task.CompletedTask;
        }

        return MoveAsync( "Outgoing" );
    }

    [RelayCommand]
    private void CancelRemoval()
    {
        IsConfirmingRemoval = false;
    }

    // The question was about the old quantity.
    partial void OnQuantityChanged( decimal? value )
    {
        IsConfirmingRemoval = false;
    }

    public void ApplyStock( StockChanged change )
    {
        if ( change.ProductId == Product.Id )
            LoadCommand.Execute( null );
    }

    public void ReloadStock()
    {
        LoadCommand.Execute( null );
    }

    private async Task MoveAsync( string direction )
    {
        Error = null;
        IsConfirmingRemoval = false;
        if ( Quantity is null || Quantity < 1 || Quantity != decimal.Truncate( Quantity.Value ) )
        {
            Error = UiLanguage.Text( "Enter a whole quantity." );
            return;
        }

        try
        {
            var request = new StockMovementRequest( Product.Id, direction, (int)Quantity, Reason.Trim() );
            var movement = await api.CreateMovementAsync( request );
            Toasts.ShowMovement( Product.Sku, Product.Name, direction, (int)Quantity, movement.Stock );
            Quantity = null;
            Reason = "";
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        await LoadAsync();
    }
}
