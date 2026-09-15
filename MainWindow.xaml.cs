using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using GateChecker.Pages;

namespace GateChecker;

public partial class MainWindow : Window
{
    private bool _sidebarLocked = false;

    private const double SidebarCollapsedWidth = 70;
    private const double SidebarExpandedWidth = 170;

    public MainWindow()
    {
        InitializeComponent();

        MainFrame.Navigate(new HomePage());
    }


    // ================================================================
    // HEADER
    // ================================================================

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;

            Left = Math.Max(0, Mouse.GetPosition(this).X - Width / 2);
            Top = 20;
        }

        DragMove();
    }


    // ================================================================
    // WINDOW BUTTONS
    // ================================================================

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }


    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState =
            WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
    }


    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }


    // ================================================================
    // SIDEBAR — MOUSE OVER
    // ================================================================

    private void Sidebar_MouseEnter(object sender, MouseEventArgs e)
    {
        if (_sidebarLocked)
            return;

        AnimateSidebar(SidebarExpandedWidth);
    }


    private void Sidebar_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_sidebarLocked)
            return;

        AnimateSidebar(SidebarCollapsedWidth);
    }


    // ================================================================
    // SIDEBAR — LOCK
    // ================================================================

    private void SidebarToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _sidebarLocked = !_sidebarLocked;

        if (_sidebarLocked)
        {
            AnimateSidebar(SidebarCollapsedWidth);
        }
    }


    // ================================================================
    // SIDEBAR ANIMATION
    // ================================================================

    private void AnimateSidebar(double targetWidth)
    {
        var animation = new DoubleAnimation
        {
            To = targetWidth,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase
            {
                EasingMode = EasingMode.EaseOut
            }
        };

        Sidebar.BeginAnimation(WidthProperty, animation);
    }


    // ================================================================
    // NAVIGATION
    // ================================================================

    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        MainFrame.Navigate(new HomePage());
    }


    private void MethodButton_Click(object sender, RoutedEventArgs e)
    {
        MainFrame.Navigate(new MethodPage());
    }


    private void GraphButton_Click(object sender, RoutedEventArgs e)
    {
        MainFrame.Navigate(new GraphPage());
    }


    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        MainFrame.Navigate(new SavePage());
    }


    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        MainFrame.Navigate(new AboutPage());
    }
}