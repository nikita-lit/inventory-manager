using IM.Client.Localization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Suppliers;

public partial class SupplierEditorViewModel( ApiClient api, Supplier? supplier )
    : EditorViewModel( "supplier", supplier is null, supplier?.Name )
{
    [ObservableProperty]
    public partial string Name { get; set; } = supplier?.Name ?? "";

    [ObservableProperty]
    public partial string Email { get; set; } = supplier?.Email ?? "";

    [ObservableProperty]
    public partial string Phone { get; set; } = supplier?.Phone ?? "";

    protected override string? Validate()
    {
        if ( string.IsNullOrWhiteSpace( Name ) )
            return UiLanguage.Text( "Enter a name." );

        return null;
    }

    protected override Task SaveItemAsync()
    {
        var request = new SupplierRequest( Name.Trim(), EmptyToNull( Email ), EmptyToNull( Phone ) );
        return api.SaveSupplierAsync( supplier?.Id, request );
    }

    protected override Task DeleteItemAsync()
    {
        return api.DeleteSupplierAsync( supplier!.Id );
    }

    private static string? EmptyToNull( string text )
    {
        if ( string.IsNullOrWhiteSpace( text ) )
            return null;

        return text.Trim();
    }
}
