using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;

namespace IM.Client.ViewModels;

public interface IListViewModel
{
    IAsyncRelayCommand LoadCommand { get; }
}

// Edit opens the editor, with null for a new record; users who may not edit get no editor.
public abstract partial class ListViewModel<T>( Action<T?>? edit ) : ViewModelBase, IListViewModel
    where T : class
{
    private int _lastRequest;

    [ObservableProperty]
    public partial ObservableCollection<T> Items { get; set; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool CanEdit => edit is not null;

    protected abstract Task<List<T>> FetchAsync();

    [RelayCommand]
    private void Add()
    {
        edit?.Invoke( null );
    }

    [RelayCommand]
    private void Edit( T item )
    {
        edit?.Invoke( item );
    }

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

            Items = new ObservableCollection<T>( items );
            IsEmpty = Items.Count == 0;
        }
        catch ( ApiException e )
        {
            if ( request == _lastRequest )
                Error = e.Message;
        }
    }
}
