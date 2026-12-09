using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Categories;

public class CategoriesViewModel( ApiClient api, Action<Category?>? edit ) : SearchableListViewModel<Category>( edit )
{
    protected override bool Matches( Category item, string term ) => Contains( item.Name, term );

    // shortcut: counts from the whole product list; add counts to the API when the catalog grows large.
    protected override async Task<List<Category>> FetchAsync()
    {
        var categories = api.GetCategoriesAsync();
        var products = await api.GetProductsAsync();
        return ( await categories )
            .Select( x => x with { Stock = StockSummary.Of( products.Where( p => p.CategoryId == x.Id ) ) } )
            .ToList();
    }
}
