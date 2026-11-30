using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Categories;

public class CategoriesViewModel( ApiClient api, Action<Category?>? edit ) : ListViewModel<Category>( edit )
{
    protected override Task<List<Category>> FetchAsync()
    {
        return api.GetCategoriesAsync();
    }
}
