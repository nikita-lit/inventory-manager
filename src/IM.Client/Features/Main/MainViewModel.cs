using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Features.Accounts;
using IM.Client.Features.Categories;
using IM.Client.Features.Login;
using IM.Client.Features.Orders;
using IM.Client.Features.Products;
using IM.Client.Features.Reports;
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

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsLoggedIn ) )]
    [NotifyPropertyChangedFor( nameof( IsProducts ) )]
    [NotifyPropertyChangedFor( nameof( IsCategories ) )]
    [NotifyPropertyChangedFor( nameof( IsSuppliers ) )]
    [NotifyPropertyChangedFor( nameof( IsStock ) )]
    [NotifyPropertyChangedFor( nameof( IsOrder ) )]
    [NotifyPropertyChangedFor( nameof( IsReports ) )]
    [NotifyPropertyChangedFor( nameof( IsAccounts ) )]
    [NotifyPropertyChangedFor( nameof( IsAdmin ) )]
    [NotifyPropertyChangedFor( nameof( UserLabel ) )]
    [NotifyPropertyChangedFor( nameof( CanMoveStock ) )]
    public partial ViewModelBase CurrentPage { get; set; }

    public bool IsLoggedIn => CurrentPage is not LoginViewModel;
    public bool IsProducts => CurrentPage is ProductsViewModel or ProductEditorViewModel;
    public bool IsCategories => CurrentPage is CategoriesViewModel or CategoryEditorViewModel;
    public bool IsSuppliers => CurrentPage is SuppliersViewModel or SupplierEditorViewModel;
    public bool IsStock => CurrentPage is StockViewModel;
    public bool IsOrder => CurrentPage is OrderViewModel;
    public bool IsReports => CurrentPage is ReportsViewModel;
    public bool IsAccounts => CurrentPage is AccountsViewModel or AccountEditorViewModel;

    // Only hide the pages, the API enforces the permission.
    public bool IsAdmin => _api.IsAdmin;
    public string UserLabel => $"{_api.Username} · {_api.Role}";
    public bool CanMoveStock => _api.IsStaff;

    public MainViewModel()
    {
        _stock = new StockUpdates( _api );
        _stock.Changed += OnStockChanged;
        _stock.Reconnected += OnStockReconnected;
        _api.SessionExpired += OnSessionExpired;
        CurrentPage = new LoginViewModel( _api, OnLoggedIn );
    }

    [RelayCommand]
    private void ShowProducts()
    {
        var page = new ProductsViewModel( _api, ForAdmin<Product>( EditProduct ) );
        CurrentPage = page;
        page.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void ShowCategories()
    {
        var page = new CategoriesViewModel( _api, ForAdmin<Category>( EditCategory ) );
        CurrentPage = page;
        page.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void ShowSuppliers()
    {
        var page = new SuppliersViewModel( _api, ForAdmin<Supplier>( EditSupplier ) );
        CurrentPage = page;
        page.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void ShowStock()
    {
        var page = new StockViewModel( _api );
        CurrentPage = page;
        page.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void ShowOrder()
    {
        _order ??= new OrderViewModel( _api );
        CurrentPage = _order;
        _order.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void ShowReports()
    {
        var page = new ReportsViewModel( _api );
        CurrentPage = page;
        page.Sales.LoadCommand.Execute( null );
        page.LowStock.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void ShowAccounts()
    {
        var page = new AccountsViewModel( _api, ForAdmin<User>( AddAccount ) );
        CurrentPage = page;
        page.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void Logout()
    {
        ShowLogin( null );
    }

    private void OnLoggedIn()
    {
        _stock.Start();
        ShowProducts();
    }

    private void OnStockChanged( StockChanged change )
    {
        if ( CurrentPage is IStockPage page )
            page.ApplyStock( change );
    }

    private void OnStockReconnected()
    {
        if ( CurrentPage is IStockPage page )
            page.ReloadStock();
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
        OpenEditor( editor );
        editor.LoadCommand.Execute( null );
    }

    private void EditCategory( Category? category )
    {
        OpenEditor( new CategoryEditorViewModel( _api, category ) );
    }

    private void EditSupplier( Supplier? supplier )
    {
        OpenEditor( new SupplierEditorViewModel( _api, supplier ) );
    }

    // Existing accounts cannot be changed, so the editor only creates new ones.
    private void AddAccount( User? user )
    {
        OpenEditor( new AccountEditorViewModel( _api ) );
    }

    private void OpenEditor( EditorViewModel editor )
    {
        var list = (IListViewModel)CurrentPage;
        editor.Closed += () =>
        {
            // The user may have opened another page while saving.
            if ( CurrentPage != editor )
                return;

            // The same list page, so its search and filter are kept.
            CurrentPage = (ViewModelBase)list;
            list.LoadCommand.Execute( null );
        };
        CurrentPage = editor;
    }

    private void OnSessionExpired()
    {
        // A late response may arrive after the user has already logged out.
        if ( IsLoggedIn )
            ShowLogin( "Your session has expired. Log in again." );
    }

    private void ShowLogin( string? message )
    {
        _stock.Stop();
        _api.Logout();
        _order = null;
        CurrentPage = new LoginViewModel( _api, OnLoggedIn ) { Error = message };
    }
}
