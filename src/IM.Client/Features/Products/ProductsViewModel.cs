using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Products;

public partial class ProductsViewModel( ApiClient api, Action<Product?>? edit ) : ListViewModel<Product>( edit ), IStockPage
{
    private static readonly Category AllCategories = new( null, "All categories" );

    public ObservableCollection<Category> Categories { get; } = [AllCategories];

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial Category? SelectedCategory { get; set; } = AllCategories;

    partial void OnSearchChanged( string value )
    {
        LoadCommand.Execute( null );
    }

    partial void OnSelectedCategoryChanged( Category? value )
    {
        LoadCommand.Execute( null );
    }

    public void ApplyStock( StockChanged change )
    {
        for ( var i = 0; i < Items.Count; i++ )
        {
            // Replacing one item keeps the scroll position, unlike replacing the list.
            if ( Items[i].Id == change.ProductId )
                Items[i] = Items[i].WithStock( change.Quantity );
        }
    }

    public void ReloadStock()
    {
        LoadCommand.Execute( null );
    }

    protected override async Task<List<Product>> FetchAsync()
    {
        if ( Categories.Count == 1 )
            await LoadCategoriesAsync();

        return await api.GetProductsAsync( SelectedCategory?.Id, Search );
    }

    private async Task LoadCategoriesAsync()
    {
        var categories = await api.GetCategoriesAsync();

        // A parallel search may have filled the list while this one was waiting.
        if ( Categories.Count > 1 )
            return;

        foreach ( var category in categories )
            Categories.Add( category );
    }
}
