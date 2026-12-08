using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace IM.Client.Localization;

public sealed class LocalizedFormat : IValueConverter
{
    public static LocalizedFormat Instance { get; } = new();

    public object Convert( object? value, Type targetType, object? parameter, CultureInfo culture )
    {
        var pattern = Application.Current!.Resources[(string)parameter!] as string;
        return pattern is null || value is null ? "" : string.Format( culture, pattern, value );
    }

    public object ConvertBack( object? value, Type targetType, object? parameter, CultureInfo culture ) =>
        throw new NotSupportedException();
}
