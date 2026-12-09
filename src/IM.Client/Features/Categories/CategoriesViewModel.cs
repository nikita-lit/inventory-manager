using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.Localization;
using IM.Client.ViewModels;

namespace IM.Client.Features.Categories;

public class CategoriesViewModel( ApiClient api, Action<Category?>? edit ) : SearchableListViewModel<Category>( edit )
{
    protected override bool Matches( Category item, string term ) => Contains( item.Name, term );

    public PdfTable CreateReport()
    {
        return new PdfTable( UiLanguage.Text( "Categories" ),
            [new( UiLanguage.Text( "Category" ), 260 ), new( UiLanguage.Text( "Products" ), 100, true ),
                new( UiLanguage.Text( "Units in stock" ), 125, true ), new( UiLanguage.Text( "Below minimum" ), 120, true ),
                new( UiLanguage.Text( "Stock value (€)" ), 165, true )],
            Present( Loaded ).Select( category => new[]
            {
                category.Name, category.Stock?.Products.ToString( "N0" ) ?? "", category.Stock?.Units.ToString( "N0" ) ?? "",
                category.Stock?.BelowMinimum.ToString( "N0" ) ?? "", category.Stock?.Value.ToString( "N2" ) ?? ""
            } ).ToArray() );
    }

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
