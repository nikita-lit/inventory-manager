using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.Localization;
using IM.Client.ViewModels;

namespace IM.Client.Features.Suppliers;

public class SuppliersViewModel( ApiClient api, Action<Supplier?>? edit, Action<Supplier>? open = null )
    : SearchableListViewModel<Supplier>( edit )
{
    public override bool IsClickable => open is not null;

    protected override void Choose( Supplier item )
    {
        open?.Invoke( item );
    }

    protected override bool Matches( Supplier item, string term ) =>
        Contains( item.Name, term ) || Contains( item.Email, term ) || Contains( item.Phone, term );

    public PdfTable CreateReport()
    {
        return new PdfTable( UiLanguage.Text( "Suppliers" ),
            [new( UiLanguage.Text( "Supplier" ), 168 ), new( UiLanguage.Text( "Email" ), 150 ), new( UiLanguage.Text( "Phone" ), 96 ),
                new( UiLanguage.Text( "Products" ), 64, true ), new( UiLanguage.Text( "Units in stock" ), 83, true ),
                new( UiLanguage.Text( "Below minimum" ), 94, true ), new( UiLanguage.Text( "Stock value (€)" ), 115, true )],
            Present( Loaded ).Select( supplier => new[]
            {
                supplier.Name, supplier.Email ?? "", supplier.Phone ?? "",
                supplier.Stock?.Products.ToString( "N0" ) ?? "", supplier.Stock?.Units.ToString( "N0" ) ?? "",
                supplier.Stock?.BelowMinimum.ToString( "N0" ) ?? "", supplier.Stock?.Value.ToString( "N2" ) ?? ""
            } ).ToArray() );
    }

    // shortcut: counts from the whole product list; add counts to the API when the catalog grows large.
    protected override async Task<List<Supplier>> FetchAsync()
    {
        var suppliers = api.GetSuppliersAsync();
        var products = await api.GetProductsAsync();
        return ( await suppliers )
            .Select( x => x with { Stock = StockSummary.Of( products.Where( p => p.SupplierId == x.Id ) ) } )
            .ToList();
    }
}
