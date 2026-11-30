using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;

namespace IM.Client.ViewModels;

public abstract partial class ListViewModel<T>( Func<Task<List<T>>> fetchItems ) : ViewModelBase
{
    [ObservableProperty]
    public partial List<T> Items { get; set; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            Items = await fetchItems();
            IsEmpty = Items.Count == 0;
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }
}
