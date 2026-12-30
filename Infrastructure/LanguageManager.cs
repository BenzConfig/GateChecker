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

        dictionaries.Add(
            new ResourceDictionary
            {
                Source = new Uri(
                    $"/Resources/Languages/{language}.xaml",
                    UriKind.Relative)
            });

        if (oldLanguageDictionary != null)
        {
            dictionaries.Remove(oldLanguageDictionary);
        }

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

public static class TextRollAnimation
{
    public static readonly DependencyProperty AnimatedTextProperty =
        DependencyProperty.RegisterAttached(
            "AnimatedText",
            typeof(string),
            typeof(TextRollAnimation),
            new PropertyMetadata(null, OnAnimatedTextChanged));

    public static string GetAnimatedText(DependencyObject obj) => (string)obj.GetValue(AnimatedTextProperty);
    public static void SetAnimatedText(DependencyObject obj, string value) => obj.SetValue(AnimatedTextProperty, value);

    private static readonly DependencyProperty SwapTimerProperty =
        DependencyProperty.RegisterAttached("SwapTimer", typeof(DispatcherTimer), typeof(TextRollAnimation));

    private static void OnAnimatedTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock textBlock) return;

        if (e.NewValue is not string newText || string.IsNullOrEmpty(newText))
            return;

        if (!textBlock.IsLoaded || string.IsNullOrEmpty(textBlock.Text))
        {
            textBlock.Text = newText;
            return;
        }

        if (textBlock.GetValue(SwapTimerProperty) is DispatcherTimer oldTimer)
        {
            oldTimer.Stop();
        }

        if (textBlock.RenderTransform is not TranslateTransform transform)
        {
            transform = new TranslateTransform();
            textBlock.RenderTransform = transform;
        }

        double delayMs = 0;

        if (Application.Current.MainWindow is Window win && win.IsVisible)
        {
            try
            {
                Point pos = textBlock.TranslatePoint(new Point(0, 0), win);
                delayMs = Math.Clamp(pos.Y * 0.05, 0, 90);
            }
            catch { }
        }

        var delay = TimeSpan.FromMilliseconds(delayMs);
        var opacityAnim = new DoubleAnimationUsingKeyFrames { BeginTime = delay };

        opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        });
        opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });

        var slideAnim = new DoubleAnimationUsingKeyFrames { BeginTime = delay };
        slideAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        slideAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-6.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        });
        slideAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(8.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(101))));
        slideAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });

        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(delayMs + 100)
        };

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            textBlock.Text = newText;
        };

        textBlock.SetValue(SwapTimerProperty, timer);
        timer.Start();

        textBlock.BeginAnimation(UIElement.OpacityProperty, opacityAnim, HandoffBehavior.SnapshotAndReplace);
        transform.BeginAnimation(TranslateTransform.YProperty, slideAnim, HandoffBehavior.SnapshotAndReplace);
    }
}