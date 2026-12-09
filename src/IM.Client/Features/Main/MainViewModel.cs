using System;
using IM.Client.Localization;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Features.Accounts;
using IM.Client.Features.Categories;
using IM.Client.Features.History;
using IM.Client.Features.Login;
using IM.Client.Features.Orders;
using IM.Client.Features.Overview;
using IM.Client.Features.Products;
using IM.Client.Features.Reports;
using IM.Client.Features.Settings;
using IM.Client.Features.Stock;
using IM.Client.Features.Suppliers;
using IM.Client.ViewModels;

namespace IM.Client.Features.Main;

public partial class MainViewModel : ViewModelBase
{
    private readonly ApiClient _api = new();
    private readonly StockUpdates _stock;

    // Kept between pages, so looking up a product does not lose an unfinished order.
    private OrderViewModel? _order;
    private int _lastToast;
    private int _navigation;

    // A page is loading in the background while the previous one stays on screen.
    [ObservableProperty]
    public partial bool IsNavigating { get; set; }

    // The message at the bottom of the window, such as "Product saved."; null hides it.
    [ObservableProperty]
    public partial Toast? CurrentToast { get; set; }

    // Today's movements for the status bar; null hides it (logged out, no access or not loaded yet).
    [ObservableProperty]
    public partial DaySummary? Today { get; set; }

    private bool _loadingToday;
    private bool _todayIsStale;

    // Grows on every logout, so an answer for the previous user is dropped.
    private int _session;

    // Set by the view while the pointer is over the toast, so it does not vanish while being read.
    public bool IsToastHovered { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsLoggedIn ) )]
    [NotifyPropertyChangedFor( nameof( IsOverview ) )]
    [NotifyPropertyChangedFor( nameof( IsHistory ) )]
    [NotifyPropertyChangedFor( nameof( IsProducts ) )]
    [NotifyPropertyChangedFor( nameof( IsCategories ) )]
    [NotifyPropertyChangedFor( nameof( IsSuppliers ) )]
    [NotifyPropertyChangedFor( nameof( IsStock ) )]
    [NotifyPropertyChangedFor( nameof( IsOrder ) )]
    [NotifyPropertyChangedFor( nameof( IsReports ) )]
    [NotifyPropertyChangedFor( nameof( IsAccounts ) )]
    [NotifyPropertyChangedFor( nameof( IsMyAccount ) )]
    [NotifyPropertyChangedFor( nameof( IsSettings ) )]
    [NotifyPropertyChangedFor( nameof( IsAdmin ) )]
    [NotifyPropertyChangedFor( nameof( IsCatalog ) )]
    [NotifyPropertyChangedFor( nameof( IsOperations ) )]
    [NotifyPropertyChangedFor( nameof( HasSubTabs ) )]
    [NotifyPropertyChangedFor( nameof( UserName ) )]
    [NotifyPropertyChangedFor( nameof( CanMoveStock ) )]
    public partial ViewModelBase CurrentPage { get; set; }

    public bool IsLoggedIn => CurrentPage is not LoginViewModel;
    public bool IsOverview => CurrentPage is OverviewViewModel;
    public bool IsHistory => CurrentPage is HistoryViewModel or OrderDetailsViewModel;
    public bool IsProducts => CurrentPage is ProductsViewModel or ProductEditorViewModel or ProductDetailsViewModel;
    public bool IsCategories => CurrentPage is CategoriesViewModel or CategoryEditorViewModel;
    public bool IsSuppliers => CurrentPage is SuppliersViewModel or SupplierEditorViewModel or SupplierDetailsViewModel;
    public bool IsStock => CurrentPage is StockViewModel;
    public bool IsOrder => CurrentPage is OrderViewModel;
    public bool IsReports => CurrentPage is ReportsViewModel;
    public bool IsAccounts => CurrentPage is AccountsViewModel or AccountDetailsViewModel or AccountEditorViewModel;
    public bool IsMyAccount => CurrentPage is MyAccountViewModel;
    public bool IsSettings => CurrentPage is SettingsViewModel;

    // The header groups the pages; the group's own pages show as tabs under it.
    public bool IsCatalog => IsProducts || IsCategories || IsSuppliers;
    public bool IsOperations => IsStock || IsOrder || IsHistory;
    public bool HasSubTabs => IsCatalog || IsOperations;

    // Only hide the pages, the API enforces the permission.
    public bool IsAdmin => _api.IsAdmin;
    public string UserName => _api.Username ?? "";
    public string UserRole => _api.Role switch
    {
        "Admin" => UiLanguage.Text( "Administrator" ),
        "WarehouseWorker" => UiLanguage.Text( "Warehouse worker" ),
        _ => _api.Role ?? ""
    };
    public bool CanMoveStock => _api.IsStaff;

    public MainViewModel()
    {
        _stock = new StockUpdates( _api );
        _stock.Changed += OnStockChanged;
        _stock.Reconnected += OnStockReconnected;
        _api.SessionExpired += OnSessionExpired;
        CurrentPage = new LoginViewModel( _api, OnLoggedIn );
        Toasts.Shown += ShowToast;

        // After midnight the status bar starts the new day even if nothing has moved yet.
        DispatcherTimer.Run( StartNewDay, TimeSpan.FromMinutes( 1 ) );
    }

    private bool StartNewDay()
    {
        if ( Today is not null && Today.Date != DateTime.Today )
            _ = LoadTodayAsync();
        return true;
    }

    [RelayCommand]
    private void ShowOverview()
    {
        var page = new OverviewViewModel( _api, OpenProduct, OpenHistory, OpenOrder, ShowLowStock, ShowReports );
        Open( page, page.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowHistory()
    {
        OpenHistory( 0 );
    }

    // tab is 0 for stock movements and 1 for orders; search pre-fills the history search.
    private void OpenHistory( int tab )
    {
        OpenHistory( tab, "" );
    }

    private void OpenHistory( int tab, string search )
    {
        var page = new HistoryViewModel( _api, OpenOrder ) { SelectedTab = tab, Search = search };
        Open( page, page.Load() );
    }

    // The products page with only the products below their minimum.
    private void ShowLowStock()
    {
        var page = new ProductsViewModel( _api, ForAdmin<Product>( EditProduct ), OpenProduct );
        page.ShowStockCommand.Execute( "Low" );
        Open( page, page.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowProducts()
    {
        var page = new ProductsViewModel( _api, ForAdmin<Product>( EditProduct ), OpenProduct );
        Open( page, page.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowCategories()
    {
        var page = new CategoriesViewModel( _api, ForAdmin<Category>( EditCategory ) );
        Open( page, page.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowSuppliers()
    {
        var page = new SuppliersViewModel( _api, ForAdmin<Supplier>( EditSupplier ), OpenSupplier );
        Open( page, page.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowStock()
    {
        var page = new StockViewModel( _api );
        Open( page, page.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowOrder()
    {
        _order ??= new OrderViewModel( _api );
        Open( _order, _order.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowReports()
    {
        var page = new ReportsViewModel( _api );
        Open( page, page.Sales.LoadCommand.ExecuteAsync( null ), page.LowStock.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowAccounts()
    {
        var page = new AccountsViewModel( _api, ForAdmin<User>( EditAccount ), OpenAccount );
        Open( page, page.LoadCommand.ExecuteAsync( null ) );
    }

    [RelayCommand]
    private void ShowMyAccount() => Open( new MyAccountViewModel( _api, UserName, UserRole, LogoutCommand, ShowLogin ) );

    [RelayCommand]
    private void ShowSettings() => Open( new SettingsViewModel() );

    [RelayCommand]
    private void Logout()
    {
        ShowLogin( null );
    }

    // The service account has no access to the history the overview shows.
    private void OnLoggedIn()
    {
        _stock.Start();
        _ = LoadTodayAsync();
        if ( _api.IsStaff )
            ShowOverview();
        else
            ShowProducts();
    }

    private void OpenProduct( Product product )
    {
        var previous = CurrentPage;
        Action<Product>? edit = null;
        if ( _api.IsAdmin )
            edit = EditProduct;

        ProductDetailsViewModel? details = null;
        Action<string>? history = null;
        if ( _api.IsStaff )
            history = search => OpenHistory( 0, search );

        details = new ProductDetailsViewModel( _api, product, () => ReturnFrom( details!, previous ), edit, history );
        Open( details, details.LoadCommand.ExecuteAsync( null ) );
    }

    private void OpenAccount( User user )
    {
        var previous = CurrentPage;
        AccountDetailsViewModel? details = null;
        details = new AccountDetailsViewModel( _api, user, () => ReturnFrom( details!, previous ), ForAdmin<User>( EditAccount ) );
        Open( details, details.LoadCommand.ExecuteAsync( null ) );
    }

    private void OpenSupplier( Supplier supplier )
    {
        var previous = CurrentPage;
        Action<Supplier>? edit = null;
        if ( _api.IsAdmin )
            edit = EditSupplier;

        SupplierDetailsViewModel? details = null;
        details = new SupplierDetailsViewModel( _api, supplier, () => ReturnFrom( details!, previous ), edit, OpenProduct );
        Open( details, details.LoadCommand.ExecuteAsync( null ) );
    }

    private void OpenOrder( OrderResponse order )
    {
        var previous = CurrentPage;
        OrderDetailsViewModel? details = null;
        details = new OrderDetailsViewModel( _api, order, () => ReturnFrom( details!, previous ), OpenProduct );
        Open( details );
    }

    // Back to the page the product or order was opened from, with its search and filters kept.
    private void ReturnFrom( ViewModelBase page, ViewModelBase previous )
    {
        if ( CurrentPage != page )
            return;

        CurrentPage = previous;
        if ( previous is IStockPage stockPage )
            stockPage.ReloadStock();
    }

    private async void ShowToast( Toast toast )
    {
        var shown = ++_lastToast;
        CurrentToast = toast;

        // An error stays until it is closed.
        if ( toast.IsError )
            return;

        await Task.Delay( 7000 );
        while ( shown == _lastToast && IsToastHovered )
            await Task.Delay( 500 );

        // A newer message keeps its own time.
        if ( shown == _lastToast )
            CurrentToast = null;
    }

    [RelayCommand]
    private void CloseToast()
    {
        _lastToast++;
        CurrentToast = null;
    }

    [RelayCommand]
    private void OpenToastHistory()
    {
        var toast = CurrentToast;
        CloseToast();
        if ( toast?.HistorySearch is not null )
            OpenHistory( toast.HistoryTab, toast.HistorySearch );
    }

    private void OnStockChanged( StockChanged change )
    {
        if ( CurrentPage is IStockPage page )
            page.ApplyStock( change );
        _ = LoadTodayAsync();
    }

    private void OnStockReconnected()
    {
        if ( CurrentPage is IStockPage page )
            page.ReloadStock();
        _ = LoadTodayAsync();
    }

    // Several changes in a row (an order of many lines) end in one more request, not one each.
    private async Task LoadTodayAsync()
    {
        if ( !CanMoveStock )
            return;
        if ( _loadingToday )
        {
            _todayIsStale = true;
            return;
        }

        // Not IsLoggedIn: right after login the login page stays on screen until the first page has loaded.
        var session = _session;
        _loadingToday = true;
        try
        {
            do
            {
                _todayIsStale = false;
                var day = DateTime.Today;
                // shortcut: counts at most the API's 500 newest movements of the day; add a summary endpoint if a day ever has more.
                var movements = await _api.GetMovementsAsync( take: 500, from: day, to: day );
                if ( session == _session )
                    Today = DaySummary.From( day, movements );
            } while ( _todayIsStale && session == _session );
        }
        catch ( ApiException )
        {
            // The status bar is extra; it keeps the last numbers rather than showing an error.
        }
        finally
        {
            _loadingToday = false;
        }
    }

    // Only hides the buttons, the API enforces the permission.
    private Action<T?>? ForAdmin<T>( Action<T?> edit )
    {
        if ( !_api.IsAdmin )
            return null;

        return edit;
    }

    private void EditProduct( Product? product )
    {
        var editor = new ProductEditorViewModel( _api, product );
        OpenEditor( editor, editor.LoadCommand.ExecuteAsync( null ) );
    }

    private void EditCategory( Category? category )
    {
        OpenEditor( new CategoryEditorViewModel( _api, category ) );
    }

    private void EditSupplier( Supplier? supplier )
    {
        OpenEditor( new SupplierEditorViewModel( _api, supplier ) );
    }

    private void EditAccount( User? user )
    {
        OpenEditor( new AccountEditorViewModel( _api, user ) );
    }

    private void OpenEditor( EditorViewModel editor, params Task[] loading )
    {
        var list = (IListViewModel)CurrentPage;
        editor.Closed += () =>
        {
            // The user may have opened another page while saving.
            if ( CurrentPage != editor )
                return;

            // The same list page, so its search and filter are kept.
            Open( (ViewModelBase)list, list.LoadCommand.ExecuteAsync( null ) );
        };
        Open( editor, loading );
    }

    // Shows the page once its data has arrived, so it does not fill in piece by piece.
    private async void Open( ViewModelBase page, params Task[] loading )
    {
        var from = CurrentPage;
        var navigation = ++_navigation;
        IsNavigating = true;
        await Task.WhenAll( loading );

        // A newer page was requested while this one was loading.
        if ( navigation != _navigation )
            return;

        IsNavigating = false;

        // The user logged out or opened something else in the meantime.
        if ( CurrentPage == from )
            CurrentPage = page;
    }

    private void OnSessionExpired()
    {
        // A late response may arrive after the user has already logged out.
        if ( IsLoggedIn )
            ShowLogin( UiLanguage.Text( "Your session has expired. Log in again." ) );
    }

    private void ShowLogin( string? message )
    {
        _stock.Stop();
        _api.Logout();
        _order = null;
        _session++;
        Today = null;
        CurrentPage = new LoginViewModel( _api, OnLoggedIn ) { Error = message };
    }
}
