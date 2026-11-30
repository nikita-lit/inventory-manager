using System.Collections.Generic;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Suppliers;

public class SuppliersViewModel( ApiClient api ) : ListViewModel<Supplier>
{
    protected override Task<List<Supplier>> FetchAsync()
    {
        return api.GetSuppliersAsync();
    }
}
