using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Suppliers;

public class SuppliersViewModel( ApiClient api ) : ListViewModel<Supplier>( api.GetSuppliersAsync ) { }
