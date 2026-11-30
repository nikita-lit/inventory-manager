using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;

namespace IM.Client.ViewModels;

// Base of the pages where the user picks a product and a quantity.
public abstract partial class ProductFormViewModel( ApiClient api ) : ViewModelBase
{
    protected ApiClient Api { get; } = api;

    [ObservableProperty]
    public partial List<Product> Products { get; set; } = [];

    [ObservableProperty]
    public partial Product? SelectedProduct { get; set; }

    // Null while the field is empty.
    [ObservableProperty]
    public partial decimal? Quantity { get; set; } = 1;

    [ObservableProperty]
    public partial string? Error { get; set; }

    [ObservableProperty]
    public partial string? Message { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        ClearMessages();
        await ReloadProductsAsync();
    }

    protected async Task ReloadProductsAsync()
    {
        try
        {
            var products = await Api.GetProductsAsync();
            var selectedId = SelectedProduct?.Id;
            Products = products;
            SelectedProduct = products.FirstOrDefault( x => x.Id == selectedId );
        }
        catch ( ApiException e )
        {
            // Do not hide the error of the action that caused the reload.
            Error ??= e.Message;
        }
    }

    protected void ClearMessages()
    {
        Error = null;
        Message = null;
    }

    protected bool ValidateSelection()
    {
        ClearMessages();

        if ( SelectedProduct is null )
            Error = "Choose a product.";
        else if ( Quantity is null || Quantity != decimal.Truncate( Quantity.Value ) )
            Error = "Enter a whole quantity.";

        return Error is null;
    }
}
