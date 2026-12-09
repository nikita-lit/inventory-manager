using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace IM.Client.Features.Main;

public partial class MainView : UserControl
{
    private const double TabletWidth = 760;
    private const double DesktopWidth = 1100;
    private MainViewModel? _viewModel;
    private int _layout = -1;

    public MainView()
    {
        InitializeComponent();
        Menu.AddHandler( Button.ClickEvent, CloseMenuAfterChoice );
    }

    protected override void OnDataContextChanged( System.EventArgs e )
    {
        base.OnDataContextChanged( e );
        if ( _viewModel is not null )
            _viewModel.PropertyChanged -= OnViewModelChanged;
        _viewModel = DataContext as MainViewModel;
        if ( _viewModel is not null )
            _viewModel.PropertyChanged += OnViewModelChanged;
        UpdateShell();
    }

    // The toast waits while the pointer is on it, so a long message can be read to the end.
    private void HoldToast( object? sender, Avalonia.Input.PointerEventArgs e )
    {
        if ( _viewModel is not null )
            _viewModel.IsToastHovered = true;
    }

    private void ReleaseToast( object? sender, Avalonia.Input.PointerEventArgs e )
    {
        if ( _viewModel is not null )
            _viewModel.IsToastHovered = false;
    }

    protected override void OnSizeChanged( SizeChangedEventArgs e )
    {
        base.OnSizeChanged( e );
        var mobile = e.NewSize.Width < 600;
        Classes.Set( "mobile", mobile );
        Classes.Set( "short", e.NewSize.Height < 700 );
        // On phones the four stock filters take a second row, so the summary needs a taller screen.
        Classes.Set( "hideCatalogSummary", e.NewSize.Height < (mobile ? 800 : 700) );
        UpdateBackdrop();
        // Changing only height (e.g. the on-screen keyboard) keeps the drawer state.
        var layout = GetLayout( e.NewSize.Width );
        if ( layout != _layout )
            UpdateShell();
    }

    private static int GetLayout( double width ) => width >= DesktopWidth ? 2 : width >= TabletWidth ? 1 : 0;

    private void OnViewModelChanged( object? sender, PropertyChangedEventArgs e )
    {
        if ( e.PropertyName == nameof( MainViewModel.IsLoggedIn ) )
            UpdateShell();
    }

    // Tablets and wider get the menu as a header; phones keep the drawer behind the menu button.
    private void UpdateShell()
    {
        _layout = GetLayout( Bounds.Width );
        var loggedIn = _viewModel?.IsLoggedIn == true;
        Classes.Set( "compact", loggedIn && _layout == 1 );
        Shell.OpenPaneLength = 256;
        Shell.DisplayMode = SplitViewDisplayMode.Overlay;
        Shell.IsPaneOpen = false;
        Header.IsVisible = loggedIn && _layout > 0;
        TopBar.IsVisible = loggedIn && _layout == 0;
        MenuButton.IsVisible = _layout == 0;
        UpdateBackdrop();
    }

    // Pages are at most 1280 wide plus their margins, so only a wider window has empty sides for the dots.
    private void UpdateBackdrop()
    {
        Backdrop.IsVisible = _viewModel?.IsLoggedIn == true && Bounds.Width >= 1440;
    }

    private void OpenMenu( object? sender, RoutedEventArgs e ) => Shell.IsPaneOpen = !Shell.IsPaneOpen;

    private void CloseMenuAfterChoice( object? sender, RoutedEventArgs e )
    {
        if ( Shell.DisplayMode == SplitViewDisplayMode.Overlay )
            Shell.IsPaneOpen = false;
    }
}
