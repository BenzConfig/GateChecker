using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;

namespace GateChecker.Pages;

public partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
    }

    private void AboutBanner_Click(object sender, RoutedEventArgs e)
    {
        System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo
            {
                FileName = "https://nrgs.tilda.ws/gatechecker",
                UseShellExecute = true
            });
    }

    private void AboutPage_MouseMove(object sender, MouseEventArgs e)
    {
        if (RevealLayer.Background is not RadialGradientBrush brush) return;

        Point mousePosition = e.GetPosition(RevealLayer);
        double width = RevealLayer.ActualWidth;
        double height = RevealLayer.ActualHeight;

        brush.Center = mousePosition;
        brush.GradientOrigin = mousePosition;

        double distanceToLeft = mousePosition.X;
        double distanceToRight = width - mousePosition.X;
        double distanceToTop = mousePosition.Y;
        double distanceToBottom = height - mousePosition.Y;

        double minDistance = Math.Min(Math.Min(distanceToLeft, distanceToRight),
                                      Math.Min(distanceToTop, distanceToBottom));

        const double fadeZone = 50.0;
        const double maxOpacity = 0.9;

        if (minDistance <= 0)
            RevealLayer.Opacity = 0;
        else if (minDistance < fadeZone)
            RevealLayer.Opacity = maxOpacity * (minDistance / fadeZone);
        else
            RevealLayer.Opacity = maxOpacity;
    }

    private void AboutPage_MouseLeave(object sender, MouseEventArgs e)
    {
        RevealLayer.Opacity = 0;
    }

    private void ApproveButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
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

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = e.Uri.AbsoluteUri,
            UseShellExecute = true
        });
        e.Handled = true;
    }

}
