using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace IM.Client.Features.Stock;

public partial class StockView : UserControl
{
    public StockView() => InitializeComponent();

    private void OpenProductPicker( object? sender, RoutedEventArgs e )
    {
        MovementForm.IsEnabled = false;
        Notice.IsEnabled = false;
        ProductSearch.IsVisible = true;
        ProductSearch.FocusSearch();
    }

    private void CloseProductPicker( object? sender, EventArgs e )
    {
        ProductSearch.IsVisible = false;
        MovementForm.IsEnabled = true;
        Notice.IsEnabled = true;
        ProductButton.Focus();
    }

    protected override void OnKeyDown( KeyEventArgs e )
    {
        base.OnKeyDown( e );
        if ( !e.Handled && e.Key == Key.Escape && ProductSearch.IsVisible )
        {
            CloseProductPicker( this, EventArgs.Empty );
            e.Handled = true;
        }
    }
}
