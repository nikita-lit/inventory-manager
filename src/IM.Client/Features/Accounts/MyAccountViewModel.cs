using CommunityToolkit.Mvvm.Input;
using IM.Client.ViewModels;

namespace IM.Client.Features.Accounts;

public sealed class MyAccountViewModel( string username, string role, IRelayCommand logoutCommand ) : ViewModelBase
{
    public string Username { get; } = username;
    public string Role { get; } = role;
    public IRelayCommand LogoutCommand { get; } = logoutCommand;
}
