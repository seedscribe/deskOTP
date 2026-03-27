using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace deskOTP.Converters;

public sealed class IssuerToColorConverter : IValueConverter
{
    private static readonly SolidColorBrush[] Brushes = CreateFrozenBrushes(
        Color.FromRgb(235, 64, 52),   // Red
        Color.FromRgb(244, 81, 30),   // Deep Orange
        Color.FromRgb(251, 140, 0),   // Orange
        Color.FromRgb(255, 179, 0),   // Amber
        Color.FromRgb(124, 179, 66),  // Light Green
        Color.FromRgb(67, 160, 71),   // Green
        Color.FromRgb(38, 166, 154),  // Teal
        Color.FromRgb(0, 151, 167),   // Cyan
        Color.FromRgb(3, 155, 229),   // Light Blue
        Color.FromRgb(30, 136, 229),  // Blue
        Color.FromRgb(57, 73, 171),   // Indigo
        Color.FromRgb(94, 53, 177),   // Deep Purple
        Color.FromRgb(142, 36, 170),  // Purple
        Color.FromRgb(194, 24, 91)    // Pink
    );

    private static SolidColorBrush[] CreateFrozenBrushes(params Color[] colors)
    {
        var brushes = new SolidColorBrush[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            var brush = new SolidColorBrush(colors[i]);
            brush.Freeze();
            brushes[i] = brush;
        }
        return brushes;
    }

    internal static uint Fnv1aHash(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return hash;
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value as string ?? "";
        var index = Fnv1aHash(text) % (uint)Brushes.Length;
        return Brushes[index];
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class IssuerToInitialConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value as string ?? "";
        if (string.IsNullOrWhiteSpace(text))
            return "?";

        // Use first letter, uppercase
        return text.Trim()[..1].ToUpperInvariant();
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
