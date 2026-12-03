using IM.Client.Api;

namespace IM.Client.ViewModels;

// A page that shows product stock and keeps it up to date.
public interface IStockPage
{
    void ApplyStock( StockChanged change );

    void ReloadStock();
}
