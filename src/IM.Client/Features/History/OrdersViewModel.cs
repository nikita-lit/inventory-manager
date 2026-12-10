using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;

namespace IM.Client.Features.History;

public class OrdersViewModel( ApiClient api, Action<OrderResponse>? open = null ) : HistoryListViewModel<OrderResponse>( null )
{
    public override bool IsClickable => open is not null;

    protected override void Choose( OrderResponse item )
    {
        open?.Invoke( item );
    }

    protected override bool Matches( OrderResponse item, string term ) =>
        Contains( item.Number, term ) || item.Lines.Any( line => Contains( line.ProductName, term ) );

    protected override bool SameItem( OrderResponse existing, OrderResponse updated )
    {
        return existing.Id == updated.Id && existing.CreatedAt == updated.CreatedAt &&
               existing.Total == updated.Total && existing.Lines.SequenceEqual( updated.Lines );
    }

    // The orders shown on screen, on every page.
    public PdfTable CreateReport()
    {
        var rows = Present( Loaded ).SelectMany( order => order.Lines.Select( line => new[]
        {
            order.Number, order.CreatedAt.LocalDateTime.ToString( "dd.MM.yyyy HH:mm" ), line.ProductName,
            line.Quantity.ToString( "N0" ), line.UnitPrice.ToString( "N2" ), line.Total.ToString( "N2" )
        } ) ).ToArray();
        return new PdfTable( "Orders",
            [new( "Order", 90 ), new( "Date", 115 ), new( "Product", 244 ), new( "Quantity", 77, true ),
                new( "Unit price (€)", 117, true ), new( "Line total (€)", 127, true )], rows );
    }

    protected override Task<List<OrderResponse>> FetchAsync()
    {
        return api.GetOrdersAsync( take: 500, from: From, to: To );
    }
}
