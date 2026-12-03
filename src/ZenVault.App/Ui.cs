using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZenVault.App;

public static class Ui
{
    public static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(23, 55, 49));
    public static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(93, 112, 106));
    public static TextBlock Text(string text, double size = 14, Brush? color = null) => new() { Text = text, FontSize = size, Foreground = color ?? Ink, Margin = new Thickness(0, 0, 0, 12) };
    public static TextBlock Heading(string text, double size = 30) { var t = Text(text, size); t.FontWeight = FontWeights.SemiBold; return t; }
    public static TextBox Input(string value = "", int max = 1024) => new() { Text = value, MaxLength = max, MinHeight = 43 };
    public static PasswordBox Secret(int max = 1024) => new() { MaxLength = max, MinHeight = 43 };
    public static void Field(Panel panel, string label, FrameworkElement input)
    {
        var text = Text(label, 12, Muted); text.Margin = new Thickness(0, 14, 0, 7); panel.Children.Add(text); panel.Children.Add(input);
        System.Windows.Automation.AutomationProperties.SetName(input, label);
    }
    public static Button Button(string text, RoutedEventHandler action, bool quiet = false)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 8, 0) };
        if (quiet) b.SetResourceReference(FrameworkElement.StyleProperty, "QuietButton");
        b.Click += action; return b;
    }
    public static Border Card(UIElement child, Thickness? padding = null) => new() { Child = child, Padding = padding ?? new Thickness(28), Background = new SolidColorBrush(Color.FromArgb(235, 249, 252, 249)), BorderBrush = new SolidColorBrush(Color.FromRgb(207, 219, 208)), BorderThickness = new Thickness(1) };
    public static StackPanel Stack() => new();
    public static StackPanel Row() => new() { Orientation = Orientation.Horizontal };
    public static ScrollViewer Scroll(UIElement content) => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    public static Window Dialog(Window owner, string title, int width = 520, int height = 650)
    {
        var w = new Window { Owner = owner, Title = title, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false };
        w.SourceInitialized += (_, _) => LocalPlatform.ExcludeFromScreenCapture(w);
        return w;
    }
    public static string SafeError(Exception e) => e switch
    {
        System.Security.Cryptography.CryptographicException => "The credentials are incorrect, or the vault has been damaged.",
        ArgumentException or InvalidDataException or InvalidOperationException => e.Message,
        _ => "The operation could not be completed. Check available disk space and folder access."
    };
}
