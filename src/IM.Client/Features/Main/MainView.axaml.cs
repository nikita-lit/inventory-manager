using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace IM.Client.Features.Main;

public partial class MainView : UserControl
{
    // Below this width the menu hides behind a button.
    private const double WideWidth = 720;

    private MainViewModel? _viewModel;
    private bool? _wasWide;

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

        // Only a switch between wide and narrow changes the menu, so it stays open while the keyboard resizes.
        var isWide = e.NewSize.Width >= WideWidth;
        if ( isWide != _wasWide )
            UpdateShell();
    }

    private void OnViewModelChanged( object? sender, PropertyChangedEventArgs e )
    {
        if ( e.PropertyName == nameof( MainViewModel.IsLoggedIn ) )
            UpdateShell();
    }

    private void UpdateShell()
    {
        var isWide = Bounds.Width >= WideWidth;
        _wasWide = isWide;

        if ( _viewModel?.IsLoggedIn != true )
        {
            Shell.DisplayMode = SplitViewDisplayMode.Overlay;
            Shell.IsPaneOpen = false;
            TopBar.IsVisible = false;
            return;
        }

        TopBar.IsVisible = !isWide;
        Shell.IsPaneOpen = isWide;
        if ( isWide )
            Shell.DisplayMode = SplitViewDisplayMode.Inline;
        else
            Shell.DisplayMode = SplitViewDisplayMode.Overlay;
    }

    private void OpenMenu( object? sender, RoutedEventArgs e )
    {
        Shell.IsPaneOpen = true;
    }

    private void CloseMenuAfterChoice( object? sender, RoutedEventArgs e )
    {
        if ( Shell.DisplayMode == SplitViewDisplayMode.Overlay )
            Shell.IsPaneOpen = false;
    }
}
