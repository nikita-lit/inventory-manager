using Avalonia.Controls;
using Avalonia.Interactivity;
using IM.Client.Controls;

namespace IM.Client.Features.History;

public partial class HistoryView : UserControl
{
    public HistoryView() { InitializeComponent(); }

    // Exports the list on the open tab.
    private async void ExportPdf( object? sender, RoutedEventArgs e )
    {
        if ( DataContext is not HistoryViewModel history )
            return;

        if ( Tabs.SelectedIndex == 0 )
            await PdfExport.SaveAsync( this, "movements.pdf", history.Movements.CreateReport() );
        else
            await PdfExport.SaveAsync( this, "orders.pdf", history.Orders.CreateReport() );
    }
}
