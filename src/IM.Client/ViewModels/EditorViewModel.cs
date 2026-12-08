using System;
using IM.Client.Localization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IM.Client.Api;

namespace IM.Client.ViewModels;

public abstract partial class EditorViewModel( string itemType, bool isNew ) : ViewModelBase
{
    public event Action? Closed;

    public bool IsNew => isNew;
    public string Title { get; } = GetTitle( itemType, isNew );
    public string DeleteQuestion => UiLanguage.Text( $"Delete this {itemType}? This cannot be undone." );

    [ObservableProperty]
    public partial string? Error { get; set; }

    [ObservableProperty]
    public partial bool IsConfirmingDelete { get; set; }

    private static string GetTitle( string itemType, bool isNew )
    {
        if ( isNew )
            return UiLanguage.Text( $"New {itemType}" );

        return UiLanguage.Text( $"Edit {itemType}" );
    }

    private static string Capitalize( string text )
    {
        return char.ToUpperInvariant( text[0] ) + text[1..];
    }

    // Returns the error message, or null when the fields are valid.
    protected abstract string? Validate();

    protected abstract Task SaveItemAsync();

    protected abstract Task DeleteItemAsync();

    protected virtual Task OnSaveFailedAsync()
    {
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        IsConfirmingDelete = false;
        Error = Validate();
        if ( Error is not null )
            return;

        try
        {
            await SaveItemAsync();
            Toasts.Show( UiLanguage.Text( $"{Capitalize( itemType )} saved." ) );
            Closed?.Invoke();
        }
        catch ( ApiException e )
        {
            Error = e.Message;
            await OnSaveFailedAsync();
        }
    }

    [RelayCommand]
    private void AskDelete()
    {
        Error = null;
        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void KeepItem()
    {
        IsConfirmingDelete = false;
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        IsConfirmingDelete = false;
        Error = null;
        try
        {
            await DeleteItemAsync();
            Toasts.Show( UiLanguage.Text( $"{Capitalize( itemType )} deleted." ) );
            Closed?.Invoke();
        }
        catch ( ApiException e )
        {
            Error = e.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        Closed?.Invoke();
    }
}
