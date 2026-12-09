using IM.Client.Localization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Categories;

public partial class CategoryEditorViewModel( ApiClient api, Category? category )
    : EditorViewModel( "category", category is null, category?.Name )
{
    [ObservableProperty]
    public partial string Name { get; set; } = category?.Name ?? "";

    protected override string? Validate()
    {
        if ( string.IsNullOrWhiteSpace( Name ) )
            return UiLanguage.Text( "Enter a name." );

        return null;
    }

    protected override Task SaveItemAsync()
    {
        return api.SaveCategoryAsync( category?.Id, new CategoryRequest( Name.Trim() ) );
    }

    protected override Task DeleteItemAsync()
    {
        return api.DeleteCategoryAsync( category!.Id!.Value );
    }
}
