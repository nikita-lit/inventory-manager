using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Platform;

namespace IM.Client.Localization;

public static class UiLanguage
{
    private static readonly Lazy<Dictionary<string, string>> Estonian = new( ReadTranslations );

    public static string Current { get; private set; } = "en";
    public static IValueConverter TranslateValue { get; } = new FuncValueConverter<string, string>( value => Text( value ?? "" ) );

    public static string Text( string text ) => Current == "et" && Estonian.Value.TryGetValue( text, out var translation ) ? translation : text;
    public static string Format( string pattern, params object?[] values ) =>
        string.Format( CultureInfo.GetCultureInfo( Current == "et" ? "et-EE" : "en-GB" ), Text( pattern ), values );

    public static void Apply( string language )
    {
        Current = language == "et" ? "et" : "en";
        var culture = CultureInfo.GetCultureInfo( Current == "et" ? "et-EE" : "en-GB" );
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        if ( Application.Current is { } app )
        {
            foreach ( var (key, translation) in Estonian.Value )
                app.Resources["L_" + string.Concat( key.Select( c => char.IsAsciiLetterOrDigit( c ) ? c : '_' ) )] =
                    Current == "et" ? translation : key;
        }
    }

    private static Dictionary<string, string> ReadTranslations()
    {
        using var stream = AssetLoader.Open( new Uri( "avares://IM.Client/Assets/Estonian.json" ) );
        using var document = JsonDocument.Parse( stream );
        return document.RootElement.EnumerateObject().ToDictionary( item => item.Name, item => item.Value.GetString()! );
    }
}
