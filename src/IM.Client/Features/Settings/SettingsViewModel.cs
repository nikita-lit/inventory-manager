using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using IM.Client.Localization;
using IM.Client.ViewModels;

namespace IM.Client.Features.Settings;

public sealed class ThemeChoice( AppearanceTheme value ) : ObservableObject
{
    public AppearanceTheme Value { get; } = value;
    public string Label => UiLanguage.Text( Value.ToString() );

    public void RefreshLabel() => OnPropertyChanged( nameof( Label ) );
}

public partial class SettingsViewModel : ViewModelBase
{
    public ThemeChoice[] Themes { get; } = Enum.GetValues<AppearanceTheme>().Select( theme => new ThemeChoice( theme ) ).ToArray();
    public string[] Languages { get; } = ["English", "Eesti"];

    public int ThemeIndex
    {
        get => Array.FindIndex( Themes, choice => choice.Value == AppearancePreferences.Current );
        set
        {
            if ( value < 0 || value >= Themes.Length || value == ThemeIndex )
                return;
            Error = AppearancePreferences.SetTheme( Themes[value].Value )
                ? null : UiLanguage.Text( "The theme could not be saved to this device." );
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    public partial string Language { get; set; } = UiLanguage.Current == "et" ? "Eesti" : "English";

    [ObservableProperty]
    public partial string? Error { get; set; }

    partial void OnLanguageChanged( string value )
    {
        Error = AppearancePreferences.SetLanguage( value == "Eesti" ? "et" : "en" )
            ? null : UiLanguage.Text( "The language could not be saved to this device." );
        foreach ( var choice in Themes )
            choice.RefreshLabel();
    }
}
