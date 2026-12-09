using IM.Client.Localization;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Products;

public partial class ProductEditorViewModel : EditorViewModel
{
    private readonly ApiClient _api;
    private Product? _product;

    [ObservableProperty]
    public partial string Sku { get; set; } = "";

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    // Text, so that both "12.5" and "12,5" work in every culture.
    [ObservableProperty]
    public partial string Price { get; set; } = "";

    // Null while the field is empty.
    [ObservableProperty]
    public partial decimal? MinimumStock { get; set; } = 0;

    [ObservableProperty]
    public partial List<Category> Categories { get; set; } = [];

    [ObservableProperty]
    public partial Category? SelectedCategory { get; set; }

    [ObservableProperty]
    public partial List<Supplier> Suppliers { get; set; } = [];

    [ObservableProperty]
    public partial Supplier? SelectedSupplier { get; set; }

    // Set when someone else has changed the product since it was opened.
    [ObservableProperty]
    public partial Product? NewerProduct { get; set; }

    public ProductEditorViewModel( ApiClient api, Product? product ) : base( "product", product is null, product?.Name )
    {
        _api = api;
        if ( product is not null )
            Show( product );
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            Categories = await _api.GetCategoriesAsync();
            Suppliers = await _api.GetSuppliersAsync();
            SelectCategoryAndSupplier();
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }

    [RelayCommand]
    private void ShowNewer()
    {
        Show( NewerProduct! );
        Title = Name;
        NewerProduct = null;
        Error = null;
    }

    protected override string? Validate()
    {
        if ( string.IsNullOrWhiteSpace( Sku ) )
            return UiLanguage.Text( "Enter a SKU." );
        if ( string.IsNullOrWhiteSpace( Name ) )
            return UiLanguage.Text( "Enter a name." );
        if ( !TryParsePrice( out _ ) )
            return UiLanguage.Text( "Enter a price with at most two decimals, for example 12.50." );
        if ( MinimumStock is null || MinimumStock != decimal.Truncate( MinimumStock.Value ) )
            return UiLanguage.Text( "Enter a whole minimum stock." );
        if ( SelectedCategory is null )
            return UiLanguage.Text( "Choose a category." );
        if ( SelectedSupplier is null )
            return UiLanguage.Text( "Choose a supplier." );

        return null;
    }

    protected override Task SaveItemAsync()
    {
        TryParsePrice( out var price );
        var request = new ProductRequest( Sku.Trim(), Name.Trim(), price, (int)MinimumStock!,
            SelectedCategory!.Id!.Value, SelectedSupplier!.Id, _product?.Version ?? 0 );
        return _api.SaveProductAsync( _product?.Id, request );
    }

    protected override Task DeleteItemAsync()
    {
        return _api.DeleteProductAsync( _product!.Id );
    }

    protected override async Task OnSaveFailedAsync()
    {
        if ( _product is null )
            return;

        try
        {
            var current = await _api.GetProductAsync( _product.Id );
            if ( current.Version != _product.Version )
                NewerProduct = current;
        }
        catch ( ApiException )
        {
            // The error of the save itself is already shown.
        }
    }

    private void Show( Product product )
    {
        _product = product;
        Sku = product.Sku;
        Name = product.Name;
        Price = product.Price.ToString( "0.00", CultureInfo.InvariantCulture );
        MinimumStock = product.MinimumStock;
        SelectCategoryAndSupplier();
    }

    private void SelectCategoryAndSupplier()
    {
        // A new product has nothing to preselect.
        if ( _product is null )
            return;

        SelectedCategory = Categories.FirstOrDefault( x => x.Id == _product.CategoryId );
        SelectedSupplier = Suppliers.FirstOrDefault( x => x.Id == _product.SupplierId );
    }

    private bool TryParsePrice( out decimal price )
    {
        var text = Price.Trim().Replace( ',', '.' );
        return decimal.TryParse( text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out price )
               && price == decimal.Round( price, 2 );
    }
}
