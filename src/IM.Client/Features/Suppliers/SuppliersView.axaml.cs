using Avalonia.Controls;
using Avalonia.Interactivity;
using IM.Client.Controls;

namespace IM.Client.Features.Suppliers;

public partial class SuppliersView : UserControl
{
    public SuppliersView() { InitializeComponent(); }

    private async void ExportPdf( object? sender, RoutedEventArgs e )
    {
        if ( DataContext is SuppliersViewModel suppliers )
            await PdfExport.SaveAsync( this, "suppliers.pdf", suppliers.CreateReport() );
    }
}
