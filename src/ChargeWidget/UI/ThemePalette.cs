using System.Windows;
using System.Windows.Media;

namespace ChargeWidget.UI;

/// <summary>
/// Flyout colours (SPEC §4.2, §4.3): Windows 11 Fluent values for light and dark, Windows' own colours in
/// High Contrast. The battery bar is a fixed traffic light: red / amber / green (STATUS D-047).
/// </summary>
internal static class ThemePalette
{
    public static readonly string[] Keys =
        ["FlyoutBackground", "Text", "SubText", "Divider", "Track", "Good", "Caution", "Critical", "Hover", "Pressed", "Focus"];

    public static void Apply(ResourceDictionary resources, bool dark, bool highContrast, bool backdrop)
    {
        if (highContrast)
        {
            Set(resources, "FlyoutBackground", SystemColors.WindowBrush);
            Set(resources, "Text", SystemColors.WindowTextBrush);
            Set(resources, "SubText", SystemColors.WindowTextBrush);
            Set(resources, "Divider", SystemColors.WindowTextBrush);
            Set(resources, "Track", SystemColors.GrayTextBrush);
            Set(resources, "Good", SystemColors.HighlightBrush);
            Set(resources, "Caution", SystemColors.HighlightBrush);
            Set(resources, "Critical", SystemColors.HighlightBrush);
            Set(resources, "Hover", SystemColors.HighlightBrush);
            Set(resources, "Pressed", SystemColors.HighlightBrush);
            Set(resources, "Focus", SystemColors.WindowTextBrush);
            return;
        }

        if (dark)
        {
            Set(resources, "FlyoutBackground", backdrop ? Brushes.Transparent : Brush("#FF2C2C2C"));
            Set(resources, "Text", Brush("#FFFFFFFF"));
            Set(resources, "SubText", Brush("#C8FFFFFF"));
            Set(resources, "Divider", Brush("#19FFFFFF"));
            Set(resources, "Track", Brush("#28FFFFFF"));
            Set(resources, "Good", Brush("#FF6CCB5F"));
            Set(resources, "Caution", Brush("#FFFCE100"));
            Set(resources, "Critical", Brush("#FFFF99A4"));
            Set(resources, "Hover", Brush("#0FFFFFFF"));
            Set(resources, "Pressed", Brush("#0AFFFFFF"));
            Set(resources, "Focus", Brush("#FFFFFFFF"));
        }
        else
        {
            Set(resources, "FlyoutBackground", backdrop ? Brushes.Transparent : Brush("#FFF3F3F3"));
            Set(resources, "Text", Brush("#E4000000"));
            Set(resources, "SubText", Brush("#9E000000"));
            Set(resources, "Divider", Brush("#0F000000"));
            Set(resources, "Track", Brush("#26000000"));
            Set(resources, "Good", Brush("#FF0F7B0F"));
            Set(resources, "Caution", Brush("#FF9D5D00"));
            Set(resources, "Critical", Brush("#FFC42B1C"));
            Set(resources, "Hover", Brush("#09000000"));
            Set(resources, "Pressed", Brush("#06000000"));
            Set(resources, "Focus", Brush("#E4000000"));
        }
    }

    private static void Set(ResourceDictionary resources, string key, Brush brush) => resources[key] = brush;

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
