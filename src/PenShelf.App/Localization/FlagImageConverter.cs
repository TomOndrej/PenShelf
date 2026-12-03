using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace PenShelf.App.Localization;

/// <summary>XAML: Source="{Binding Converter={x:Static loc:FlagImageConverter.Instance}}" on a <see cref="UiLanguage"/>.</summary>
public sealed class FlagImageConverter : IValueConverter
{
    public static FlagImageConverter Instance { get; } = new();

    private static readonly ConcurrentDictionary<Uri, Bitmap> Cache = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is UiLanguage language
            ? Cache.GetOrAdd(language.FlagUri, uri => new Bitmap(AssetLoader.Open(uri)))
            : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
