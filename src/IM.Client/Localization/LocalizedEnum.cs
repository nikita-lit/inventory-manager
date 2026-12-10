using Avalonia.Data.Converters;

namespace IM.Client.Localization;

public static class LocalizedEnum
{
    public static IValueConverter Instance { get; } =
        new FuncValueConverter<object, string>( value => UiLanguage.Text( value?.ToString() ?? "" ) );
}
