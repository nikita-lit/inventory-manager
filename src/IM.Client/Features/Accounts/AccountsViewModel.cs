using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

public class AccountsViewModel( ApiClient api, Action<User?>? edit ) : ListViewModel<User>( edit )
{
    protected override Task<List<User>> FetchAsync()
    {
        return api.GetUsersAsync();
    }
}
