using System;
using IM.Client.Localization;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;

namespace IM.Client.ViewModels;

public interface IListViewModel
{
    IAsyncRelayCommand LoadCommand { get; }
}

// The paging part of a list, so one pager control serves every list page.
public interface IPagedList
{
    string PageText { get; }
    bool HasPages { get; }
    IRelayCommand PreviousPageCommand { get; }
    IRelayCommand NextPageCommand { get; }
}

// Edit opens the editor, with null for a new record; users who may not edit get no editor.
public abstract partial class ListViewModel<T>( Action<T?>? edit ) : ViewModelBase, IListViewModel, IPagedList
    where T : class
{
    public const int PageSize = 25;

    private int _lastRequest;
    private List<T> _shown = [];
    private int _page;

    [ObservableProperty]
    public partial ObservableCollection<T> Items { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasItems ) )]
    public partial bool IsEmpty { get; set; }

    // Hide the initial empty state until the first answer.
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( HasItems ) )]
    public partial bool HasLoaded { get; set; }

    // Choosing a row opens it; lists whose rows open nothing are not clickable.
    [ObservableProperty]
    public partial T? SelectedItem { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool CanEdit => edit is not null;
    public bool HasItems => HasLoaded && !IsEmpty;
    public virtual bool IsClickable => CanEdit;

    // Everything the last request returned, before filtering, sorting and paging.
    protected List<T> Loaded { get; private set; } = [];

    public string PageText => UiLanguage.Format( "{0}–{1} of {2}", _page * PageSize + 1,
        Math.Min( (_page + 1) * PageSize, _shown.Count ), _shown.Count );
    public bool HasPages => _shown.Count > PageSize;

    protected abstract Task<List<T>> FetchAsync();

    protected virtual void Choose( T item )
    {
        edit?.Invoke( item );
    }

    partial void OnItemsChanged( ObservableCollection<T> value )
    {
        HasLoaded = true;
    }

    partial void OnSelectedItemChanged( T? value )
    {
        if ( value is null )
            return;

        SelectedItem = null;
        Choose( value );
    }

    // Lets a page filter and sort the loaded list.
    protected virtual IEnumerable<T> Present( List<T> items )
    {
        return items;
    }

    protected void Show( List<T> items, bool toFirstPage = true )
    {
        Loaded = items;
        Refresh( toFirstPage );
    }

    // Shows the loaded list again, for example after the filter or sort order changed.
    protected void Refresh( bool toFirstPage = true )
    {
        _shown = Present( Loaded ).ToList();
        if ( toFirstPage )
            _page = 0;

        ShowPage( preserveItems: !toFirstPage && HasLoaded );
    }

    [RelayCommand]
    private void PreviousPage()
    {
        if ( _page == 0 )
            return;

        _page--;
        ShowPage();
    }

    [RelayCommand]
    private void NextPage()
    {
        if ( ( _page + 1 ) * PageSize >= _shown.Count )
            return;

        _page++;
        ShowPage();
    }

    protected virtual bool SameItem( T existing, T updated ) => EqualityComparer<T>.Default.Equals( existing, updated );

    private void ShowPage( bool preserveItems = false )
    {
        // The list may have become shorter than the current page.
        _page = Math.Min( _page, Math.Max( 0, ( _shown.Count - 1 ) / PageSize ) );
        var page = _shown.Skip( _page * PageSize ).Take( PageSize ).ToList();
        if ( preserveItems )
        {
            var commonCount = Math.Min( Items.Count, page.Count );
            for ( var i = 0; i < commonCount; i++ )
            {
                if ( !SameItem( Items[i], page[i] ) )
                    Items[i] = page[i];
            }

            while ( Items.Count > page.Count )
                Items.RemoveAt( Items.Count - 1 );
            for ( var i = commonCount; i < page.Count; i++ )
                Items.Add( page[i] );

            OnPropertyChanged( nameof( Items ) );
        }
        else
        {
            Items = new ObservableCollection<T>( page );
        }
        IsEmpty = _shown.Count == 0;
        OnPropertyChanged( nameof( PageText ) );
        OnPropertyChanged( nameof( HasPages ) );
    }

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
        try
        {
            var items = await FetchAsync();

            // A newer search is already running, so this result is outdated.
            if ( request != _lastRequest )
                return;

            Show( items, toFirstPage: false );
            Error = null;
        }
        catch ( ApiException e )
        {
            if ( request == _lastRequest )
            {
                Error = e.Message;
                HasLoaded = true;
            }
        }
    }
}
