using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Products;

public class ProductsViewModel( ApiClient api ) : ListViewModel<Product>( api.GetProductsAsync ) { }
