using System;
using System.IO;
using Avalonia;
using Avalonia.Styling;

namespace IM.Client.Features.Settings;

public enum AppearanceTheme { System, Light, Dark }

public static class AppearancePreferences
{
    private static Func<string, string?>? _readBrowserValue;
    private static Func<string, string, bool>? _writeBrowserValue;

    public static AppearanceTheme Current { get; private set; }

    public static void UseBrowserStorage( Func<string, string?> read, Func<string, string, bool> write )
    {
        _readBrowserValue = read;
        _writeBrowserValue = write;
    }

    internal static void Initialize()
    {
        var stored = Read( "appearance" );
        IM.Client.Localization.UiLanguage.Apply( Read( "language" ) ?? "en" );
        Apply( Enum.TryParse<AppearanceTheme>( stored, out var theme ) && Enum.IsDefined( theme )
            ? theme : AppearanceTheme.System );
    }

    internal static bool SetTheme( AppearanceTheme theme )
    {
        Apply( theme );
        return Write( "appearance", theme.ToString() );
    }

    private static string? Read( string key )
    {
        try
        {
            if ( OperatingSystem.IsBrowser() )
                return _readBrowserValue?.Invoke( key );
            return GetFilePath( key ) is { } path && File.Exists( path ) ? File.ReadAllText( path ) : null;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException ) { return null; }
    }

    internal static bool SetLanguage( string language )
    {
        IM.Client.Localization.UiLanguage.Apply( language );
        return Write( "language", language );
    }

    private static bool Write( string key, string value )
    {
        if ( OperatingSystem.IsBrowser() )
            return _writeBrowserValue?.Invoke( key, value ) == true;

        if ( GetFilePath( key ) is not { } path )
            return false;

        try
        {
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            File.WriteAllText( path, value );
            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }

    private static string? GetFilePath( string key )
    {
        var directory = Environment.GetFolderPath( Environment.SpecialFolder.LocalApplicationData );
        return string.IsNullOrEmpty( directory ) ? null : Path.Combine( directory, "InventoryManager", key );
    }

    private static void Apply( AppearanceTheme theme )
    {
        Current = theme;
        if ( Application.Current is { } app )
            app.RequestedThemeVariant = theme switch
            {
                AppearanceTheme.Light => ThemeVariant.Light,
                AppearanceTheme.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };
    }
}
