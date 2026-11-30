using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;

namespace IM.Client.ViewModels;

public abstract partial class ListViewModel<T> : ViewModelBase
{
    private int _lastRequest;

    [ObservableProperty]
    public partial List<T> Items { get; set; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    protected abstract Task<List<T>> FetchAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        var request = ++_lastRequest;
        Error = null;
        try
        {
            var items = await FetchAsync();

            // A newer search is already running, so this result is outdated.
            if ( request != _lastRequest )
                return;

            Items = items;
            IsEmpty = Items.Count == 0;
        }
        catch ( ApiException e )
        {
            if ( request == _lastRequest )
                Error = e.Message;
        }
    }
}
