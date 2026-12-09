using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Orders;

// One order from the history, with links to its products.
public partial class OrderDetailsViewModel( ApiClient api, OrderResponse order, Action back, Action<Product> openProduct )
    : ViewModelBase
{
    public OrderResponse Order { get; } = order;
    public int ProductCount => Order.Lines.Count;

    // Choosing a line opens its product.
    [ObservableProperty]
    public partial OrderLineInfo? SelectedLine { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private void Back()
    {
        back();
    }

    async partial void OnSelectedLineChanged( OrderLineInfo? value )
    {
        if ( value is null )
            return;

        SelectedLine = null;
        await OpenProductAsync( value );
    }

    // The order keeps only the name, so the current product is loaded first; it may have been deleted.
    public async Task OpenProductAsync( OrderLineInfo line )
    {
        Error = null;
        try
        {
            openProduct( await api.GetProductAsync( line.ProductId ) );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }
}
