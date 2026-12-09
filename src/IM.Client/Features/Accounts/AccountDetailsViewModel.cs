using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Localization;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

// One part of the app and whether the account's role may use it.
public record Permission( string Area, bool IsAllowed )
{
    public string Status => UiLanguage.Text( IsAllowed ? "Allowed" : "No access" );
}

// An account's profile: who it is, its role and what that role may do. edit is null where it cannot be changed here.
public partial class AccountDetailsViewModel( ApiClient api, User user, Action back, Action<User>? edit )
    : ViewModelBase, IListViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor( nameof( Permissions ), nameof( AllowedCount ), nameof( CanEdit ), nameof( IsService ) )]
    public partial User User { get; set; } = user;

    [ObservableProperty]
    public partial string? Error { get; set; }

    public bool CanEdit => edit is not null && User.CanBeManaged;
    public bool IsService => User.Role == "Service";
    public int AreaCount => Permissions.Count;
    public int AllowedCount => Permissions.Count( x => x.IsAllowed );

    // The same rules the API applies to each role.
    public List<Permission> Permissions
    {
        get
        {
            var staff = User.Role is "Admin" or "WarehouseWorker";
            var admin = User.Role == "Admin";
            return
            [
                new( UiLanguage.Text( "View products and stock" ), true ),
                new( UiLanguage.Text( "Record stock movements" ), staff ),
                new( UiLanguage.Text( "Create orders" ), staff ),
                new( UiLanguage.Text( "View the history" ), staff ),
                new( UiLanguage.Text( "Edit products, categories and suppliers" ), admin ),
                new( UiLanguage.Text( "View reports" ), admin ),
                new( UiLanguage.Text( "Manage accounts" ), admin ),
                new( UiLanguage.Text( "Create the nightly low stock report" ), IsService )
            ];
        }
    }

    // Why the account has no Edit button, or null when it has one.
    public string? LockedReason
    {
        get
        {
            if ( User.IsCurrentUser )
                return UiLanguage.Text( "This is your account. Change your password under My account." );
            if ( IsService )
                return UiLanguage.Text( "The nightly report job signs in with this account. It is set up on the server." );
            return null;
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        try
        {
            // It may have been changed or deleted in the editor opened from here.
            var current = ( await api.GetUsersAsync() ).FirstOrDefault( x => x.Id == User.Id );
            if ( current is null )
            {
                Error = UiLanguage.Text( "This account no longer exists." );
                return;
            }

            User = AccountsViewModel.Describe( current, api );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }

    [RelayCommand]
    private void Back()
    {
        back();
    }

    [RelayCommand]
    private void Edit()
    {
        edit?.Invoke( User );
    }
}
