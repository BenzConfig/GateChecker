using System.Windows;

namespace GateChecker.Infrastructure;

public static class SidebarButton
{
    public static readonly DependencyProperty BackgroundOpacityProperty =
        DependencyProperty.RegisterAttached(
            "BackgroundOpacity",
            typeof(double),
            typeof(SidebarButton),
            new FrameworkPropertyMetadata(1.0));

    public static void SetBackgroundOpacity(
        DependencyObject element,
        double value)
    {
        element.SetValue(
            BackgroundOpacityProperty,
            value);
    }

    public static double GetBackgroundOpacity(
        DependencyObject element)
    {
        return (double)element.GetValue(
            BackgroundOpacityProperty);
    }
}