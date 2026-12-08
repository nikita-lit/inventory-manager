using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.History;

// Stock movements and orders, with the newest first.
public partial class HistoryViewModel( ApiClient api ) : ViewModelBase, IStockPage
{
    public MovementsViewModel Movements { get; } = new( api );
    public OrdersViewModel Orders { get; } = new( api );

    public Task Load()
    {
        return Task.WhenAll( Movements.LoadCommand.ExecuteAsync( null ), Orders.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private Task RefreshAsync()
    {
        return Load();
    }

    // A change means a new movement, and maybe a new order.
    public void ApplyStock( StockChanged change )
    {
        _ = Load();
    }

    public void ReloadStock()
    {
        _ = Load();
    }
}
