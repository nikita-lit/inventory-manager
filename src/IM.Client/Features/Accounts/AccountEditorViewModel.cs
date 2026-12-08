using IM.Client.Localization;
using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

// Creates a warehouse worker account; the API decides the role.
public partial class AccountEditorViewModel( ApiClient api ) : EditorViewModel( "account", true )
{
    [ObservableProperty]
    public partial string Username { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    protected override string? Validate()
    {
        if ( string.IsNullOrWhiteSpace( Username ) )
            return UiLanguage.Text( "Enter a username." );
        if ( Password.Length < 8 )
            return UiLanguage.Text( "The password must be at least 8 characters long." );

        return null;
    }

    protected override Task SaveItemAsync()
    {
        return api.CreateUserAsync( new CreateUserRequest( Username.Trim(), Password ) );
    }

    protected override Task DeleteItemAsync()
    {
        throw new NotSupportedException( "Accounts cannot be deleted." );
    }
}
