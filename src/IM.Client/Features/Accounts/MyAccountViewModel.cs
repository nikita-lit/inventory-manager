using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;
using IM.Client.Localization;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

// signOut shows the login page with a message, because a new password ends the current session.
public sealed partial class MyAccountViewModel( ApiClient api, string username, string role, IRelayCommand logoutCommand,
    Action<string?> signOut ) : ViewModelBase
{
    public string Username { get; } = username;
    public string Role { get; } = role;
    public IRelayCommand LogoutCommand { get; } = logoutCommand;

    // The service account's password belongs to the server configuration.
    public bool CanChangePassword => api.IsStaff;

    // The form opens on request, because passwords change rarely.
    [ObservableProperty]
    public partial bool IsChangingPassword { get; set; }

    [ObservableProperty]
    public partial string CurrentPassword { get; set; } = "";

    [ObservableProperty]
    public partial string NewPassword { get; set; } = "";

    [ObservableProperty]
    public partial string RepeatPassword { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private void StartPasswordChange()
    {
        IsChangingPassword = true;
    }

    [RelayCommand]
    private void CancelPasswordChange()
    {
        IsChangingPassword = false;
        CurrentPassword = "";
        NewPassword = "";
        RepeatPassword = "";
        Error = null;
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        Error = Validate();
        if ( Error is not null )
            return;

        try
        {
            await api.ChangeOwnPasswordAsync( CurrentPassword, NewPassword );
            signOut( UiLanguage.Text( "Password changed. Log in with the new password." ) );
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }

    private string? Validate()
    {
        if ( CurrentPassword.Length == 0 )
            return UiLanguage.Text( "Enter your current password." );
        if ( NewPassword.Length < 8 )
            return UiLanguage.Text( "The password must be at least 8 characters long." );
        if ( NewPassword != RepeatPassword )
            return UiLanguage.Text( "The new passwords do not match." );

        return null;
    }
}
