using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

public class AccountsViewModel( ApiClient api, Action<User?>? edit ) : SearchableListViewModel<User>( edit )
{
    // The signed-in admin and the service account cannot be changed here.
    protected override void Choose( User item )
    {
        if ( item.CanBeManaged )
            base.Choose( item );
    }

    protected override bool Matches( User item, string term ) => Contains( item.Username, term ) || Contains( item.RoleLabel, term );

    protected override async Task<List<User>> FetchAsync()
    {
        var users = await api.GetUsersAsync();
        return users.Select( x => x with
        {
            CanBeManaged = x.Role != "Service" && x.Username != api.Username,
            IsCurrentUser = x.Username == api.Username
        } ).ToList();
    }
}
