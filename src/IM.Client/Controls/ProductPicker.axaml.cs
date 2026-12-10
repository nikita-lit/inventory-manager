using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using IM.Client.Api;
using IM.Client.Features.Stock;

namespace IM.Client.Controls;

public partial class ProductPicker : UserControl
{
    public event EventHandler? CloseRequested;

    public ProductPicker() => InitializeComponent();

    public void FocusSearch() => Filters.FocusSearch();

    private void Close( object? sender, RoutedEventArgs e ) => CloseRequested?.Invoke( this, EventArgs.Empty );

    private void ChooseProduct( object? sender, RoutedEventArgs e )
    {
        if ( sender is Button { DataContext: Product product } && DataContext is StockViewModel stock )
        {
            stock.SelectedProduct = product;
            CloseRequested?.Invoke( this, EventArgs.Empty );
        }
    }
}
