using GateChecker.Pages;
using System;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace GateChecker;

public partial class MainWindow : Window
{
    private bool _sidebarLocked = true;

    private const double SidebarCollapsedWidth = 70;
    private const double SidebarExpandedWidth = 170;



    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public PointStruct ptReserved;
        public PointStruct ptMaxSize;
        public PointStruct ptMaxPosition;
        public PointStruct ptMinTrackSize;
        public PointStruct ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointStruct
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(
        IntPtr hMonitor,
        ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(
        IntPtr hwnd,
        uint dwFlags);

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private const int WM_GETMINMAXINFO = 0x0024;



    public MainWindow()
    {
        InitializeComponent();

        Sidebar.Width = SidebarExpandedWidth;

        MainFrame.Navigate(new HomePage());
        UpdateMaximizeIcon();
    }

    private void SetActiveButton(Button activeButton)
    {
        HomeButton.Tag = null;
        MethodButton.Tag = null;
        GraphButton.Tag = null;
        SaveButton.Tag = null;
        AboutButton.Tag = null;

        activeButton.Tag = "Active";
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        var source = PresentationSource.FromVisual(this) as HwndSource;

        source?.AddHook(WindowProc);
    }

    private IntPtr WindowProc(
        IntPtr hwnd,
        int msg,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            WmGetMinMaxInfo(hwnd, lParam);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void WmGetMinMaxInfo(IntPtr hwnd, IntPtr lParam)
    {
        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);

        IntPtr monitor = MonitorFromWindow(
            hwnd,
            MONITOR_DEFAULTTONEAREST);

        if (monitor != IntPtr.Zero)
        {
            var monitorInfo = new MONITORINFO
            {
                cbSize = Marshal.SizeOf<MONITORINFO>()
            };

            GetMonitorInfo(monitor, ref monitorInfo);

            RECT workArea = monitorInfo.rcWork;
            RECT monitorArea = monitorInfo.rcMonitor;

            mmi.ptMaxPosition.X =
                workArea.Left - monitorArea.Left;

            mmi.ptMaxPosition.Y =
                workArea.Top - monitorArea.Top;

            mmi.ptMaxSize.X =
                workArea.Right - workArea.Left;

            mmi.ptMaxSize.Y =
                workArea.Bottom - workArea.Top;
        }

        Marshal.StructureToPtr(mmi, lParam, true);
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
        if (WindowState == WindowState.Maximized)
        {
            // Сначала переходим в оконный режим
            WindowState = WindowState.Normal;

            // Уменьшаем окно в 1.5 раза
            Width = Width / 1.5;
            Height = Height / 1.5;

            // Центрируем окно по рабочей области экрана
            Left = (SystemParameters.WorkArea.Width - Width) / 2;
            Top = (SystemParameters.WorkArea.Height - Height) / 2;
        }
        else
        {
            // Разворачиваем на весь экран
            WindowState = WindowState.Maximized;
        }

        UpdateMaximizeIcon();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }


    // ================================================================
    // MAXIMIZE ICON
    // ================================================================
    private void UpdateMaximizeIcon()
    {
        MaximizeIcon.Source = new BitmapImage(
            new Uri(
                WindowState == WindowState.Maximized
                    ? "/Assets/Images/Buttons/Controls/shrink.png"
                    : "/Assets/Images/Buttons/Controls/expand.png",
                UriKind.Relative));
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizeIcon();
    }


    // ================================================================
    // SIDEBAR — MOUSE OVER
    // ================================================================

    private void SetSidebarButtonsBackground(bool visible)
    {
        string state = visible ? "Expanded" : "Collapsed";

        HomeButton.Tag = state;
        MethodButton.Tag = state;
        GraphButton.Tag = state;
        SaveButton.Tag = state;
        AboutButton.Tag = state;
        SidebarToggleButton.Tag = state;
    }

    private void Sidebar_MouseEnter(object sender, MouseEventArgs e)
    {
        if (_sidebarLocked)
            return;

        AnimateSidebar(SidebarExpandedWidth);

        SetSidebarTextsVisibility(Visibility.Visible);
        SetSidebarButtonsBackground(true);

        SidebarToggleText.Text = "Закрепить";
    }

    private void Sidebar_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_sidebarLocked)
            return;

        AnimateSidebar(SidebarCollapsedWidth);

        SetSidebarTextsVisibility(Visibility.Collapsed);
        SetSidebarButtonsBackground(false);
    }


    // ================================================================
    // SIDEBAR — LOCK
    // ================================================================

    private void SidebarToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _sidebarLocked = !_sidebarLocked;

        if (_sidebarLocked)
        {
            // Фиксируем панель в развёрнутом состоянии
            AnimateSidebar(SidebarExpandedWidth);

            SetSidebarTextsVisibility(Visibility.Visible);
            SetSidebarButtonsBackground(true);

            SidebarToggleText.Text = "Свернуть";
        }
        else
        {
            // Переводим панель в режим hover
            AnimateSidebar(SidebarCollapsedWidth);

            SetSidebarTextsVisibility(Visibility.Collapsed);
            SetSidebarButtonsBackground(false);
        }
    }


    private void SetSidebarTextsVisibility(Visibility visibility)
    {
        HomeText.Visibility = visibility;
        MethodText.Visibility = visibility;
        GraphText.Visibility = visibility;
        SaveText.Visibility = visibility;
        AboutText.Visibility = visibility;
        SidebarToggleText.Visibility = visibility;
    }


    // ================================================================
    // SIDEBAR ANIMATION
    // ================================================================

    private void AnimateSidebar(double targetWidth)
    {
        var animation = new GridLengthAnimation
        {
            From = new GridLength(
                SidebarColumn.ActualWidth,
                GridUnitType.Pixel),

            To = new GridLength(
                targetWidth,
                GridUnitType.Pixel),

            Duration = TimeSpan.FromMilliseconds(180),

            EasingFunction = new CubicEase
            {
                EasingMode = EasingMode.EaseOut
            }
        };

        SidebarColumn.BeginAnimation(
            ColumnDefinition.WidthProperty,
            animation);
    }

    public class GridLengthAnimation : AnimationTimeline
    {
        public GridLength From
        {
            get => (GridLength)GetValue(FromProperty);
            set => SetValue(FromProperty, value);
        }

        public static readonly DependencyProperty FromProperty =
            DependencyProperty.Register(
                nameof(From),
                typeof(GridLength),
                typeof(GridLengthAnimation));

        public GridLength To
        {
            get => (GridLength)GetValue(ToProperty);
            set => SetValue(ToProperty, value);
        }

        public static readonly DependencyProperty ToProperty =
            DependencyProperty.Register(
                nameof(To),
                typeof(GridLength),
                typeof(GridLengthAnimation));

        public IEasingFunction? EasingFunction
        {
            get => (IEasingFunction?)GetValue(EasingFunctionProperty);
            set => SetValue(EasingFunctionProperty, value);
        }

        public static readonly DependencyProperty EasingFunctionProperty =
            DependencyProperty.Register(
                nameof(EasingFunction),
                typeof(IEasingFunction),
                typeof(GridLengthAnimation));

        public override Type TargetPropertyType =>
            typeof(GridLength);

        protected override Freezable CreateInstanceCore()
        {
            return new GridLengthAnimation();
        }

        public override object GetCurrentValue(
            object defaultOriginValue,
            object defaultDestinationValue,
            AnimationClock animationClock)
        {
            double progress = animationClock.CurrentProgress ?? 0;

            if (EasingFunction != null)
                progress = EasingFunction.Ease(progress);

            double from = From.Value;
            double to = To.Value;

            double value = from + ((to - from) * progress);

            return new GridLength(value, GridUnitType.Pixel);
        }
    }


    // ================================================================
    // NAVIGATION
    // ================================================================
    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(HomeButton);

        MainFrame.Navigate(new HomePage());
    }

    private void MethodButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(MethodButton);

        MainFrame.Navigate(new MethodPage());
    }

    private void GraphButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(GraphButton);

        MainFrame.Navigate(new GraphPage());
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(SaveButton);

        MainFrame.Navigate(new SavePage());
    }

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(AboutButton);

        MainFrame.Navigate(new AboutPage());
    }


}