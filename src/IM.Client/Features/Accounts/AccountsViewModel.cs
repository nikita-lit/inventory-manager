using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

// open shows an account's profile; without it a row opens the editor, as the Edit button does.
public class AccountsViewModel( ApiClient api, Action<User?>? edit, Action<User>? open = null ) : SearchableListViewModel<User>( edit )
{
    // The cards count every account, whatever the search shows.
    public int AccountCount => Loaded.Count;
    public int AdminCount => Loaded.Count( user => user.Role == "Admin" );
    public int WorkerCount => Loaded.Count( user => user.Role == "WarehouseWorker" );
    public int ServiceCount => Loaded.Count( user => user.Role == "Service" );

    protected override void OnPropertyChanged( PropertyChangedEventArgs e )
    {
        base.OnPropertyChanged( e );
        if ( e.PropertyName == nameof( Items ) )
        {
            OnPropertyChanged( nameof( AccountCount ) );
            OnPropertyChanged( nameof( AdminCount ) );
            OnPropertyChanged( nameof( WorkerCount ) );
            OnPropertyChanged( nameof( ServiceCount ) );
        }
    }

    public override bool IsClickable => open is not null || CanEdit;

    // Any account opens its profile; only one that can be changed opens the editor.
    protected override void Choose( User item )
    {
        if ( open is not null )
            open( item );
        else if ( item.CanBeManaged )
            base.Choose( item );
    }

    protected override bool Matches( User item, string term ) => Contains( item.Username, term ) || Contains( item.RoleLabel, term );

    protected override async Task<List<User>> FetchAsync()
    {
        var users = await api.GetUsersAsync();
        return users.Select( x => Describe( x, api ) ).ToList();
    }

    // The signed-in admin and the service account cannot be changed here.
    public static User Describe( User user, ApiClient api )
    {
        return user with
        {
            CanBeManaged = user.Role != "Service" && user.Username != api.Username,
            IsCurrentUser = user.Username == api.Username
        };
    }
}
