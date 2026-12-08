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

    protected override void OnSizeChanged( SizeChangedEventArgs e )
    {
        base.OnSizeChanged( e );
        var mobile = e.NewSize.Width < 600;
        Classes.Set( "mobile", mobile );
        Classes.Set( "short", e.NewSize.Height < 700 );
        Classes.Set( "hideCatalogSummary", e.NewSize.Height < (mobile ? 760 : 700) );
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

    private void UpdateShell()
    {
        _layout = GetLayout( Bounds.Width );
        var loggedIn = _viewModel?.IsLoggedIn == true;
        Classes.Set( "compact", loggedIn && _layout == 1 );
        Shell.OpenPaneLength = _layout == 1 ? 84 : 256;
        Shell.DisplayMode = loggedIn && _layout > 0 ? SplitViewDisplayMode.Inline : SplitViewDisplayMode.Overlay;
        Shell.IsPaneOpen = loggedIn && _layout > 0;
        // On wider screens the menu and the page title already show where the user is.
        TopBar.IsVisible = loggedIn && _layout == 0;
        MenuButton.IsVisible = _layout == 0;
    }

    private void OpenMenu( object? sender, RoutedEventArgs e ) => Shell.IsPaneOpen = !Shell.IsPaneOpen;

    private void CloseMenuAfterChoice( object? sender, RoutedEventArgs e )
    {
        if ( Shell.DisplayMode == SplitViewDisplayMode.Overlay )
            Shell.IsPaneOpen = false;
    }
}
