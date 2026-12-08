using Avalonia.Data.Converters;
using Avalonia.Media;
using System.Globalization;
namespace Explorer.App;
public sealed class DiffBrush : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as string) switch { "+" => Brush.Parse("#E2F4E8"), "−" => Brush.Parse("#FCE5E5"), _ => Brushes.White };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
