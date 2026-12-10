using Avalonia.Controls;

namespace IM.Client.Controls;

public partial class ProductFormFilters : UserControl
{
    public ProductFormFilters() => InitializeComponent();

    public void FocusSearch() => SearchBox.Focus();
}
