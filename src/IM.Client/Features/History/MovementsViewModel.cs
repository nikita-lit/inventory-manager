using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Localization;

namespace IM.Client.Features.History;

public partial class MovementsViewModel( ApiClient api ) : HistoryListViewModel<StockMovementInfo>( null )
{
    // "All", "Incoming" or "Outgoing".
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsAllShown ), nameof( IsIncomingShown ), nameof( IsOutgoingShown ) )]
    public partial string Direction { get; set; } = "All";

    public bool IsAllShown => Direction == "All";
    public bool IsIncomingShown => Direction == "Incoming";
    public bool IsOutgoingShown => Direction == "Outgoing";
    public override bool IsFiltered => base.IsFiltered || Direction != "All";

    // Asked first, because a reversal changes the stock and cannot be reversed itself.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasPendingReversal ) )]
    public partial StockMovementInfo? PendingReversal { get; set; }

    public bool HasPendingReversal => PendingReversal is not null;

    [RelayCommand]
    private void AskReverse( StockMovementInfo movement )
    {
        Error = null;
        PendingReversal = movement;
    }

    [RelayCommand]
    private void CancelReverse()
    {
        PendingReversal = null;
    }

    [RelayCommand]
    private async Task ReverseAsync()
    {
        var movement = PendingReversal;
        if ( movement is null )
            return;

        PendingReversal = null;
        try
        {
            var reversal = await api.ReverseMovementAsync( movement.Id );
            // Undoing a delivery takes the units out again, and undoing a removal puts them back.
            var before = reversal.Stock + movement.Quantity;
            if ( movement.Direction != "Incoming" )
                before = reversal.Stock - movement.Quantity;
            Toasts.Show( new Toast( UiLanguage.Format( "Movement undone: {0}", movement.ProductName ),
                Detail: Toasts.StockChange( before, reversal.Stock ) ) );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        await LoadCommand.ExecuteAsync( null );
    }

    [RelayCommand]
    private void ShowDirection( string direction )
    {
        Direction = direction;
        Refresh();
    }

    protected override bool Matches( StockMovementInfo item, string term ) =>
        Contains( item.ProductName, term ) || Contains( item.Sku, term ) || Contains( item.Source, term ) ||
        Contains( item.OrderNumber, term );

    protected override IEnumerable<StockMovementInfo> Present( List<StockMovementInfo> items )
    {
        var shown = base.Present( items );
        if ( Direction != "All" )
            shown = shown.Where( movement => movement.Direction == Direction );

        return shown;
    }

    // The rows shown on screen, on every page.
    public PdfTable CreateReport()
    {
        return new PdfTable( "Stock movements",
            [new( "Date", 105 ), new( "SKU", 85 ), new( "Product", 143 ), new( "Direction", 72 ),
                new( "Quantity", 70, true ), new( "Reason", 199 ), new( "Order", 102 )],
            Present( Loaded ).Select( x => new[]
            {
                x.OccurredAt.LocalDateTime.ToString( "dd.MM.yyyy HH:mm" ), x.Sku, x.ProductName, x.Direction,
                x.Quantity.ToString( "N0" ), x.Source, x.OrderNumber ?? ""
            } ).ToArray() );
    }

    protected override Task<List<StockMovementInfo>> FetchAsync()
    {
        return api.GetMovementsAsync( take: 500, from: From, to: To );
    }
}
