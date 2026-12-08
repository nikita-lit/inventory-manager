using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.History;

public class OrdersViewModel( ApiClient api ) : ListViewModel<OrderResponse>( null )
{
    protected override bool SameItem( OrderResponse existing, OrderResponse updated )
    {
        return existing.Id == updated.Id && existing.CreatedAt == updated.CreatedAt &&
               existing.Total == updated.Total && existing.Lines.SequenceEqual( updated.Lines );
    }

    public PdfTable CreateReport()
    {
        var rows = Loaded.SelectMany( order => order.Lines.Select( line => new[]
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
        return api.GetOrdersAsync( take: 500 );
    }
}
