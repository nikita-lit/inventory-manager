using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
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
