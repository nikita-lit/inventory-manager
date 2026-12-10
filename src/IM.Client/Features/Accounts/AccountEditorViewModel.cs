using System.Text.RegularExpressions;
using IM.Client.Localization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

public record RoleChoice( string Value, string Label );

// Creates a warehouse worker, or changes the role and password of an existing account.
public partial class AccountEditorViewModel( ApiClient api, User? user = null )
    : EditorViewModel( "account", user is null, user?.Username )
{
    public RoleChoice[] Roles { get; } =
    [
        new( "WarehouseWorker", UiLanguage.Text( "Warehouse worker" ) ),
        new( "Admin", UiLanguage.Text( "Administrator" ) )
    ];

    [ObservableProperty]
    public partial string Username { get; set; } = user?.Username ?? "";

    // For a new account the password; for an existing one a new password, empty keeps the old one.
    [ObservableProperty]
    public partial string Password { get; set; } = "";

    // An index into Roles.
    [ObservableProperty]
    public partial int RoleIndex { get; set; } = user?.Role == "Admin" ? 1 : 0;

    // Usernames are lowercase, so "Alex" becomes "alex" instead of being refused.
    private string NewUsername => Username.Trim().ToLowerInvariant();

    protected override string? Validate()
    {
        if ( IsNew && string.IsNullOrWhiteSpace( Username ) )
            return UiLanguage.Text( "Enter a username." );
        // The same rule as the API, so the user gets the hint instead of the raw pattern.
        if ( IsNew && !Regex.IsMatch( NewUsername, "^[a-z0-9._-]+$" ) )
            return UiLanguage.Text( "Use lowercase letters, digits, dots, dashes or underscores." );
        if ( ( IsNew || Password.Length > 0 ) && Password.Length < 8 )
            return UiLanguage.Text( "The password must be at least 8 characters long." );

        return null;
    }

    protected override async Task SaveItemAsync()
    {
        if ( user is null )
        {
            await api.CreateUserAsync( new CreateUserRequest( NewUsername, Password ) );
            return;
        }

        var role = Roles[RoleIndex].Value;
        if ( role != user.Role )
            await api.ChangeUserRoleAsync( user.Id, role );
        if ( Password.Length > 0 )
            await api.ResetPasswordAsync( user.Id, Password );
    }

    protected override Task DeleteItemAsync()
    {
        return api.DeleteUserAsync( user!.Id );
    }
}
