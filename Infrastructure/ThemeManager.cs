using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GateChecker.Infrastructure;

public static class ThemeManager
{
    public static string CurrentTheme { get; private set; } = "DarkTheme";

    private static ResourceDictionary? _activeThemeDictionary;

    private static readonly string SettingsPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "GateChecker",
    "theme.txt");

    public static void Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;

            string savedTheme = File.ReadAllText(SettingsPath).Trim();

            if (savedTheme is "DarkTheme" or "LightTheme")
            {
                ApplyThemeDictionary(savedTheme);
            }
        }

        catch (IOException)
        {
        }

        catch (UnauthorizedAccessException)
        {
        }

    }

    private static void SaveTheme(string theme)
    {
        try
        {
            string? directory = Path.GetDirectoryName(SettingsPath);
            if (directory == null)
                return;

            Directory.CreateDirectory(directory);
            File.WriteAllText(SettingsPath, theme);
        }

        catch (IOException)
        {
        }

        catch (UnauthorizedAccessException)
        {
        }

    }

    public static void SetTheme(string theme, Point? origin = null)
    {
        if (CurrentTheme == theme)
            return;

        if (Application.Current.MainWindow is Window window &&
            window.Content is FrameworkElement root &&
            window.FindName("ThemeTransitionOverlay") is Image overlay &&
            root.ActualWidth > 0 && root.ActualHeight > 0)
        {
            double width = root.ActualWidth;
            double height = root.ActualHeight;

            Point center = origin ?? new Point(width * 0.25, height * 0.5);

            double maxRadius = new[]
            {
                Distance(center.X, center.Y),
                Distance(width - center.X, center.Y),
                Distance(center.X, height - center.Y),
                Distance(width - center.X, height - center.Y)
            }.Max() + 10;

            var dpi = VisualTreeHelper.GetDpi(window);
            int pixelWidth = (int)Math.Round(width * dpi.DpiScaleX);
            int pixelHeight = (int)Math.Round(height * dpi.DpiScaleY);

            var rtb = new RenderTargetBitmap(
                pixelWidth,
                pixelHeight,
                dpi.PixelsPerInchX,
                dpi.PixelsPerInchY,
                PixelFormats.Pbgra32);

            var bgVisual = new DrawingVisual();
            using (var dc = bgVisual.RenderOpen())
            {
                var bgBrush = window.Background
                              ?? (Application.Current.TryFindResource("BackgroundBrush") as Brush)
                              ?? Brushes.Black;
                dc.DrawRectangle(bgBrush, null, new Rect(0, 0, width, height));
            }

            rtb.Render(bgVisual);
            rtb.Render(root);
            rtb.Freeze();


            var fullRect = new RectangleGeometry(new Rect(0, 0, width, height));
            var holeCircle = new EllipseGeometry(center, 0, 0);

            overlay.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, fullRect, holeCircle);
            overlay.Source = rtb;
            overlay.Visibility = Visibility.Visible;

            window.Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
            {
                ApplyThemeDictionary(theme);

                window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                {
                    var duration = TimeSpan.FromMilliseconds(480);
                    var easing = new CubicEase { EasingMode = EasingMode.EaseInOut };

                    var radiusAnim = new DoubleAnimation
                    {
                        From = 0,
                        To = maxRadius,
                        Duration = duration,
                        EasingFunction = easing
                    };

                    radiusAnim.Completed += (_, _) =>
                    {
                        overlay.Visibility = Visibility.Collapsed;
                        overlay.Source = null;
                        overlay.Clip = null;
                    };

                    holeCircle.BeginAnimation(EllipseGeometry.RadiusXProperty, radiusAnim);
                    holeCircle.BeginAnimation(EllipseGeometry.RadiusYProperty, radiusAnim);
                });
            });
        }

        else
        {
            ApplyThemeDictionary(theme);
        }
    }

    private static double Distance(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    private static void ApplyThemeDictionary(string theme)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;

        _activeThemeDictionary ??= dictionaries
            .FirstOrDefault(d => d.Source?.OriginalString.Contains("/Resources/Themes/") == true);

        var newThemeDictionary = new ResourceDictionary
        {
            Source = new Uri($"/Resources/Themes/{theme}.xaml", UriKind.Relative)
        };

        if (_activeThemeDictionary != null)
        {
            int index = dictionaries.IndexOf(_activeThemeDictionary);

            if (index >= 0)
            {
                dictionaries.RemoveAt(index);
                dictionaries.Insert(index, newThemeDictionary);
            }

            else
            {
                dictionaries.Insert(0, newThemeDictionary);
            }
        }

        else
        {
            dictionaries.Insert(0, newThemeDictionary);
        }

        _activeThemeDictionary = newThemeDictionary;
        CurrentTheme = theme;
        SaveTheme(theme);
    }

}
