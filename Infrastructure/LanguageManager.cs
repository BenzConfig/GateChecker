using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GateChecker.Infrastructure;

public static class LanguageManager
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GateChecker",
        "language.txt");

    public static string CurrentLanguage { get; private set; } = "Russian";

    public static void Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;

            string savedLanguage = File.ReadAllText(SettingsPath).Trim();

            if (savedLanguage is "Russian" or "English")
            {
                ApplyLanguageDictionary(savedLanguage);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static void SetLanguage(string language, bool animate = true)
    {
        if (CurrentLanguage == language)
            return;

        if (animate &&
            Application.Current.MainWindow is Window window &&
            window.Content is FrameworkElement root &&
            window.FindName("ThemeTransitionOverlay") is Image overlay &&
            overlay.Visibility != Visibility.Visible &&
            root.ActualWidth > 0 && root.ActualHeight > 0)
        {
            var dpi = VisualTreeHelper.GetDpi(window);
            var rtb = new RenderTargetBitmap(
                (int)Math.Round(root.ActualWidth * dpi.DpiScaleX),
                (int)Math.Round(root.ActualHeight * dpi.DpiScaleY),
                dpi.PixelsPerInchX,
                dpi.PixelsPerInchY,
                PixelFormats.Pbgra32);

            rtb.Render(root);
            rtb.Freeze();

            overlay.BeginAnimation(UIElement.OpacityProperty, null);
            overlay.Clip = null;
            overlay.Effect = null;
            overlay.Opacity = 1.0;
            overlay.Source = rtb;
            overlay.Visibility = Visibility.Visible;

            ApplyLanguageDictionary(language);

            var fadeOut = new DoubleAnimation
            {
                From = 1.0,
                To = 0.0,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            fadeOut.Completed += (_, _) =>
            {
                overlay.BeginAnimation(UIElement.OpacityProperty, null);
                overlay.Visibility = Visibility.Collapsed;
                overlay.Source = null;
                overlay.Opacity = 1.0;
            };

            overlay.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }
        else
        {
            ApplyLanguageDictionary(language);
        }
    }


    private static void ApplyLanguageDictionary(string language)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;

        ResourceDictionary? oldLanguageDictionary = dictionaries
            .FirstOrDefault(d => d.Source?.OriginalString.Contains("/Resources/Languages/") == true);

        if (oldLanguageDictionary != null)
        {
            dictionaries.Remove(oldLanguageDictionary);
        }

        dictionaries.Add(
            new ResourceDictionary
            {
                Source = new Uri(
                    $"/Resources/Languages/{language}.xaml",
                    UriKind.Relative)
            });

        CurrentLanguage = language;
        SaveLanguage(language);
    }

    private static void SaveLanguage(string language)
    {
        try
        {
            string? directory = Path.GetDirectoryName(SettingsPath);
            if (directory == null)
                return;

            Directory.CreateDirectory(directory);
            File.WriteAllText(SettingsPath, language);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
