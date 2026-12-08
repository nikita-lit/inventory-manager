using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Categories;

public class CategoriesViewModel( ApiClient api, Action<Category?>? edit ) : SearchableListViewModel<Category>( edit )
{
    protected override bool Matches( Category item, string term ) => Contains( item.Name, term );

    protected override Task<List<Category>> FetchAsync()
    {
        return api.GetCategoriesAsync();
    }
}
