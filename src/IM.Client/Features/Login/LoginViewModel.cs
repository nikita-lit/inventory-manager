using IM.Client.Localization;
using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.ViewModels;

namespace IM.Client.Features.Login;

public partial class LoginViewModel( ApiClient api, Action onLoggedIn ) : ViewModelBase
{
    public LoginPreview Preview { get; } = new();

    [ObservableProperty]
    public partial string Username { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if ( string.IsNullOrWhiteSpace( Username ) || string.IsNullOrWhiteSpace( Password ) )
        {
            Error = UiLanguage.Text( "Enter your username and password." );
            return;
        }

        Error = null;
        try
        {
            // Every username is lowercase, so "Admin" signs in as "admin".
            await api.LoginAsync( Username.Trim().ToLowerInvariant(), Password );
            onLoggedIn();
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }
}
