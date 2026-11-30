using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Stock;

public partial class StockViewModel( ApiClient api ) : ProductFormViewModel( api )
{
    public string[] Directions { get; } = ["Incoming", "Outgoing"];

    [ObservableProperty]
    public partial string Direction { get; set; } = "Incoming";

    [ObservableProperty]
    public partial string Reason { get; set; } = "";

    [RelayCommand]
    private async Task SaveAsync()
    {
        if ( !ValidateSelection() )
            return;

        var product = SelectedProduct!;
        try
        {
            var request = new StockMovementRequest( product.Id, Direction, (int)Quantity!, Reason.Trim() );
            var movement = await Api.CreateMovementAsync( request );

            Message = $"Saved. {product.Name} stock is now {movement.Stock}.";
            Quantity = 1;
            Reason = "";
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }

        await ReloadProductsAsync();
    }
}
