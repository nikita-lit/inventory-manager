using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.History;

public class MovementsViewModel( ApiClient api ) : ListViewModel<StockMovementInfo>( null )
{
    public PdfTable CreateReport()
    {
        return new PdfTable( "Stock movements",
            [new( "Date", 105 ), new( "SKU", 85 ), new( "Product", 143 ), new( "Direction", 72 ),
                new( "Quantity", 70, true ), new( "Reason", 199 ), new( "Order", 102 )],
            Loaded.Select( x => new[]
            {
                x.OccurredAt.LocalDateTime.ToString( "dd.MM.yyyy HH:mm" ), x.Sku, x.ProductName, x.Direction,
                x.Quantity.ToString( "N0" ), x.Reason ?? "", x.OrderId?.ToString( "N" )[..8].ToUpperInvariant() ?? ""
            } ).ToArray() );
    }

    protected override Task<List<StockMovementInfo>> FetchAsync()
    {
        return api.GetMovementsAsync( take: 500 );
    }
}
