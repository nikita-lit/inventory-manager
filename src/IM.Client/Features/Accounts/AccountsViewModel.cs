using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

public class AccountsViewModel( ApiClient api, Action<User?>? edit ) : SearchableListViewModel<User>( edit )
{
    protected override bool Matches( User item, string term ) => Contains( item.Username, term ) || Contains( item.RoleLabel, term );

    protected override Task<List<User>> FetchAsync()
    {
        return api.GetUsersAsync();
    }
}
