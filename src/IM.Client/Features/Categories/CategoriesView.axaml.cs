using Avalonia.Controls;
using Avalonia.Interactivity;
using IM.Client.Controls;

namespace IM.Client.Features.Categories;

public partial class CategoriesView : UserControl
{
    public CategoriesView() { InitializeComponent(); }

    private async void ExportPdf( object? sender, RoutedEventArgs e )
    {
        if ( DataContext is CategoriesViewModel categories )
            await PdfExport.SaveAsync( this, "categories.pdf", categories.CreateReport() );
    }
}
