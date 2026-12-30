using GateChecker.Infrastructure;
using System;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GateChecker.Pages;

public partial class SettingsPage : Page
{
    private Point? _lastThemeClickOrigin;

    private readonly DispatcherTimer _notificationTimer = new()
    {
        Interval = TimeSpan.FromSeconds(2.0)
    };

    public SettingsPage()
    {
        InitializeComponent();
        UpdateLanguageButtons();
        UpdateThemeButtons();

        _notificationTimer.Tick += (_, _) => HideSuccessNotification();
    }

    private void ApplyLanguageButton_Click(object sender, RoutedEventArgs e)
    {
        string selectedTheme = LightTheme.IsChecked == true ? "LightTheme" : "DarkTheme";
        string selectedLanguage = RussianButton.IsChecked == true ? "Russian" : "English";

        bool themeChanged = ThemeManager.CurrentTheme != selectedTheme;
        bool languageChanged = LanguageManager.CurrentLanguage != selectedLanguage;

        if (themeChanged && languageChanged)
        {
            LanguageManager.SetLanguage(selectedLanguage, animate: false);
            ThemeManager.SetTheme(selectedTheme, _lastThemeClickOrigin);
        }

        else if (themeChanged)
        {
            ThemeManager.SetTheme(selectedTheme, _lastThemeClickOrigin);
        }

        else if (languageChanged)
        {
            LanguageManager.SetLanguage(selectedLanguage, animate: false);
        }

        ShowSuccessNotification();
    }

    private void UpdateThemeButtons()
    {
        if (ThemeManager.CurrentTheme == "LightTheme")
        {
            LightTheme.IsChecked = true;
        }

        else
        {
            DarkTheme.IsChecked = true;
        }
    }

    private void UpdateLanguageButtons()
    {
        if (LanguageManager.CurrentLanguage == "English")
        {
            EnglishButton.IsChecked = true;
        }

        else
        {
            RussianButton.IsChecked = true;
        }
    }

    private void ShowSuccessNotification()
    {
        SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
        SuccessNotification.Opacity = 0;
        SuccessNotification.Visibility = Visibility.Visible;

        var fadeIn = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(200),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };

        fadeIn.Completed += (_, _) =>
        {
            SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
            SuccessNotification.Opacity = 1;
        };

        SuccessNotification.BeginAnimation(UIElement.OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);

        _notificationTimer.Stop();
        _notificationTimer.Start();
    }

    private void HideSuccessNotification()
    {
        _notificationTimer.Stop();
        if (SuccessNotification.Visibility != Visibility.Visible)
            return;

        SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
        SuccessNotification.SetCurrentValue(UIElement.OpacityProperty, SuccessNotification.Opacity);

        var fadeOut = new DoubleAnimation
        {
            To = 0,
            Duration = TimeSpan.FromMilliseconds(200),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            FillBehavior = FillBehavior.HoldEnd
        };

        fadeOut.Completed += (_, _) =>
        {
            SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
            SuccessNotification.Visibility = Visibility.Collapsed;
            SuccessNotification.Opacity = 1;
        };

        SuccessNotification.BeginAnimation(UIElement.OpacityProperty, fadeOut, HandoffBehavior.SnapshotAndReplace);
    }

    private void ApproveButton_MouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not Button button) return;
        if (button.Template.FindName("RevealLayer", button) is not Border revealLayer) return;
        if (revealLayer.Background is not RadialGradientBrush brush) return;

        Point mousePosition = e.GetPosition(button);
        brush.Center = mousePosition;
        brush.GradientOrigin = mousePosition;
    }

    private void ApproveButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Application.Current.MainWindow is Window mainWindow)
        {
            _lastThemeClickOrigin = e.GetPosition(mainWindow);
        }

        if (sender is not Button button) return;
        if (button.Template.FindName("PressFill", button) is not Border pressFill) return;

        Point mousePosition = e.GetPosition(button);

        double fillWidth = pressFill.Width;
        double fillHeight = pressFill.Height;

        pressFill.Margin = new Thickness(
            mousePosition.X - fillWidth / 2,
            mousePosition.Y - fillHeight / 2,
            0,
            0);
    }
}
