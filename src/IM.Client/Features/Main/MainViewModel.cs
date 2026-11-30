using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Features.Login;
using IM.Client.Features.Orders;
using IM.Client.Features.Products;
using IM.Client.Features.Stock;
using IM.Client.Features.Suppliers;
using IM.Client.ViewModels;

namespace IM.Client.Features.Main;

public partial class MainViewModel : ViewModelBase
{
    private readonly ApiClient _api = new();

    // Kept between pages, so looking up a product does not lose an unfinished order.
    private OrderViewModel? _order;

    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( IsLoggedIn ) )]
    [NotifyPropertyChangedFor( nameof( IsProducts ) )]
    [NotifyPropertyChangedFor( nameof( IsSuppliers ) )]
    [NotifyPropertyChangedFor( nameof( IsStock ) )]
    [NotifyPropertyChangedFor( nameof( IsOrder ) )]
    public partial ViewModelBase CurrentPage { get; set; }

    public bool IsLoggedIn => CurrentPage is not LoginViewModel;
    public bool IsProducts => CurrentPage is ProductsViewModel;
    public bool IsSuppliers => CurrentPage is SuppliersViewModel;
    public bool IsStock => CurrentPage is StockViewModel;
    public bool IsOrder => CurrentPage is OrderViewModel;

    public MainViewModel()
    {
        _api.SessionExpired += OnSessionExpired;
        CurrentPage = new LoginViewModel( _api, ShowProducts );
    }

    [RelayCommand]
    private void ShowProducts()
    {
        var page = new ProductsViewModel( _api );
        CurrentPage = page;
        page.LoadCommand.Execute( null );
    }

    [RelayCommand]
    private void ShowSuppliers()
    {
        var page = new SuppliersViewModel( _api );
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
    private void Logout()
    {
        ShowLogin( null );
    }

    private void OnSessionExpired()
    {
        // A late response may arrive after the user has already logged out.
        if ( IsLoggedIn )
            ShowLogin( "Your session has expired. Log in again." );
    }

    private void ShowLogin( string? message )
    {
        _api.Logout();
        _order = null;
        CurrentPage = new LoginViewModel( _api, ShowProducts ) { Error = message };
    }
}
