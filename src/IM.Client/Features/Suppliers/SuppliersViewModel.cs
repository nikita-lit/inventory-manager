using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Suppliers;

public class SuppliersViewModel( ApiClient api, Action<Supplier?>? edit ) : SearchableListViewModel<Supplier>( edit )
{
    protected override bool Matches( Supplier item, string term ) =>
        Contains( item.Name, term ) || Contains( item.Email, term ) || Contains( item.Phone, term );

    protected override Task<List<Supplier>> FetchAsync()
    {
        return api.GetSuppliersAsync();
    }
}
