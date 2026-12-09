using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace IM.Client.Features.Orders;

public partial class OrderView : UserControl
{
    private const double CartSidebarWidth = 900;

    public OrderView() { InitializeComponent(); }

    protected override void OnSizeChanged( SizeChangedEventArgs e )
    {
        base.OnSizeChanged( e );
        var narrow = e.NewSize.Width < CartSidebarWidth;
        Classes.Set( "narrow", narrow );
        if ( !narrow )
            Classes.Set( "cartOpen", false );
    }

    protected override void OnKeyDown( KeyEventArgs e )
    {
        base.OnKeyDown( e );
        if ( !e.Handled && e.Key == Key.Escape && Classes.Contains( "cartOpen" ) && CloseCartButton.IsEffectivelyEnabled )
        {
            ShowCart( false );
            e.Handled = true;
        }
    }

    private void OpenCart( object? sender, RoutedEventArgs e ) => ShowCart( true );

    private void CloseCart( object? sender, RoutedEventArgs e ) => ShowCart( false );

    private void ShowCart( bool show )
    {
        Classes.Set( "cartOpen", show );
        (show ? CloseCartButton : OpenCartButton).Focus();
    }
}
