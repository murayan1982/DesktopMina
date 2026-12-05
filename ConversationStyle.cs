using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal static class ConversationStyle
{
    public static readonly Brush Paper = ColorBrush(0xF7, 0xF8, 0xF4);
    public static readonly Brush Surface = Brushes.White;
    public static readonly Brush Ink = ColorBrush(0x20, 0x32, 0x2A);
    public static readonly Brush Muted = ColorBrush(0x4A, 0x60, 0x55);
    public static readonly Brush Line = ColorBrush(0xAD, 0xBF, 0xB4);
    public static readonly Brush Accent = ColorBrush(0x2C, 0x61, 0x4B);
    public static readonly Brush ReplyTint = ColorBrush(0xEB, 0xF4, 0xED);
    public static readonly Brush ActiveTint = ColorBrush(0xDB, 0xEF, 0xE1);
    public static readonly Brush Error = ColorBrush(0x8E, 0x35, 0x2D);
    private static readonly Style PrimaryButton = PrimaryButtonStyle();

    public static Button Button(string caption, bool primary = false)
    {
        var button = new Button
        {
            Content = caption,
            Background = primary ? Accent : Surface,
            BorderBrush = primary ? Accent : Line,
            Padding = new Thickness(11, 4, 11, 4),
            MinHeight = 30,
        };
        if (primary)
            button.Style = PrimaryButton;
        else
            button.Foreground = Ink;
        return button;
    }

    public static TextBlock StatusBlock()
    {
        return new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(0, 5, 0, 0),
            Visibility = Visibility.Collapsed,
        };
    }

    public static void SetStatus(TextBlock block, string text, bool error = false)
    {
        block.Text = text;
        block.Foreground = error ? Error : Muted;
        block.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static Brush ColorBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static Style PrimaryButtonStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(Control.ForegroundProperty, Muted));
        style.Triggers.Add(disabled);
        return style;
    }
}
