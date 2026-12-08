using Avalonia.Controls;
using Avalonia.Interactivity;
using IM.Client.Controls;

namespace IM.Client.Features.Products;

public partial class ProductsView : UserControl
{
    public ProductsView() { InitializeComponent(); }

    // Saving a file needs the window, which only the view knows.
    private async void ExportPdf( object? sender, RoutedEventArgs e )
    {
        if ( DataContext is ProductsViewModel products )
            await PdfExport.SaveAsync( this, "products.pdf", products.CreateReport() );
    }
}
