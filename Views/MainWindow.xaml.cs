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
using System.Windows.Shell;
using GateChecker.Infrastructure;
using System.Collections.Generic;

namespace GateChecker;

public partial class MainWindow : Window
{
    private HomePage? _homePage;
    private SulfurPage? _sulfurPage;
    private bool _sidebarLocked = true;
    private bool _sidebarHoverOpen;
    private double _normalWidth;
    private double _normalHeight;
    private double _normalLeft;
    private double _normalTop;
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
    private static extern bool GetCursorPos(out PointStruct lpPoint);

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
    
        NavigateToHomePage();
        SaveNormalWindowState();
        UpdateMaximizeIcon();
    }

    // NAVIGATE TO SELECTED HOME PAGE
    private void NavigateToHomePage()
    {
        if (HomePagePreference.CurrentPage == HomePageType.SulfurComposition)
        {
            _sulfurPage ??= new SulfurPage(SelectedSulfurMethod);
            _sulfurPage.UpdateSelectedMethod(SelectedSulfurMethod);
            MainFrame.Navigate(_sulfurPage);
        }
        else
        {
            // CREATE HOME PAGE ONLY ONCE
            _homePage ??= new HomePage(SelectedMethod);

            // UPDATE SELECTED METHOD
            _homePage.UpdateSelectedMethod(SelectedMethod);

            // RETURN TO EXISTING PAGE
            MainFrame.Navigate(_homePage);
        }
    }

    private void SaveNormalWindowState()
    {
        _normalWidth = Width;
        _normalHeight = Height;
        _normalLeft = Left;
        _normalTop = Top;
    }

    private void SetActiveButton(Button activeButton)
    {
        HomeButton.Tag = null;
        MethodButton.Tag = null;
        GraphButton.Tag = null;
        SaveButton.Tag = null;
        ViewButton.Tag = null;
        SettingsButton.Tag = null;
        AboutButton.Tag = null;
        ConverterButton.Tag = null;

        activeButton.Tag = "Active";
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        var source = PresentationSource.FromVisual(this) as HwndSource;

        if (source == null)
            return;

        source.AddHook(WindowProc);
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

        // Минимальный размер окна
        mmi.ptMinTrackSize.X = (int)MinWidth;
        mmi.ptMinTrackSize.Y = (int)MinHeight;

        Marshal.StructureToPtr(mmi, lParam, true);
    }

    // SELECTED METHOD
    public string SelectedMethod { get; private set; } = "2020";
    public string SelectedSulfurMethod { get; private set; } = "53367";

    public void SetSelectedMethod(string method)
    {
        SelectedMethod = method;

        if (MainFrame.Content is HomePage homePage)
        {
            homePage.UpdateSelectedMethod(method);
        }
    }

    public void SetSelectedSulfurMethod(string method)
    {
        SelectedSulfurMethod = method;

        if (MainFrame.Content is SulfurPage sulfurPage)
        {
            sulfurPage.UpdateSelectedMethod(method);
        }
    }

    // HEADER
    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        // Двойной клик — переключение режима окна
        if (e.ClickCount == 2)
        {
            ToggleWindowState();
            return;
        }

        // Обычный клик — перемещение окна
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;

            Width = _normalWidth;
            Height = _normalHeight;
            Left = _normalLeft;
            Top = _normalTop;
        }

        DragMove();
    }

    // WINDOW BUTTONS
    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleWindowState();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ToggleWindowState()
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;

            Width = MinWidth;
            Height = MinHeight;

            IntPtr hwnd = new WindowInteropHelper(this).Handle;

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

                Left = workArea.Left +
                       (workArea.Right - workArea.Left - Width) / 2;

                Top = workArea.Top +
                      (workArea.Bottom - workArea.Top - Height) / 2;
            }

            SaveNormalWindowState();
        }

        else
        {
            SaveNormalWindowState();

            WindowState = WindowState.Maximized;
        }

        UpdateMaximizeIcon();
    }

    // MAXIMIZE ICON
    private void UpdateMaximizeIcon()
    {
        MaximizeIcon.Data = Geometry.Parse(
            WindowState == WindowState.Maximized
                ? "M 2.2,3 H 5.8 A 1.2,1.2 0 0 1 7,4.2 V 7.8 A 1.2,1.2 0 0 1 5.8,9 H 2.2 A 1.2,1.2 0 0 1 1,7.8 V 4.2 A 1.2,1.2 0 0 1 2.2,3 Z M 3.5,1 H 7.5 A 1.5,1.5 0 0 1 9,2.5 V 6.5"
                : "M 3,1.5 H 7 A 1.5,1.5 0 0 1 8.5,3 V 7 A 1.5,1.5 0 0 1 7,8.5 H 3 A 1.5,1.5 0 0 1 1.5,7 V 3 A 1.5,1.5 0 0 1 3,1.5 Z");
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizeIcon();
    }

    // SIDEBAR — MOUSE OVER
    private bool _sidebarIgnoreHover;

    private void SetSidebarButtonsBackground(bool expanded)
    {
        Button[] buttons =
        [
        HomeButton,
        MethodButton,
        GraphButton,
        SaveButton,
        ViewButton,
        SettingsButton,
        ConverterButton,
        AboutButton,
        SidebarToggleButton
        ];

        foreach (Button button in buttons)
        {
            if (expanded)
            {
                button.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
            }
            else
            {
                button.Background = Brushes.Transparent;
            }
        }
    }

    private void Sidebar_MouseEnter(object sender, MouseEventArgs e)
    {
        if (_sidebarIgnoreHover)
            return;

        TryExpandSidebarOnHover();
    }   

    private void Sidebar_MouseMove(object sender, MouseEventArgs e)
    {
        if (_sidebarIgnoreHover)
            return;

        TryExpandSidebarOnHover();
    }

    private void Sidebar_MouseLeave(object sender, MouseEventArgs e)
    {
        _sidebarIgnoreHover = false;

        if (_sidebarLocked)
            return;

        // Курсор ушёл в левую полоску ресайза окна — не сворачиваем панель.
        if (IsCursorOnLeftResizeBorder())
            return;

        CollapseSidebarOnHover();
    }

    private void TryExpandSidebarOnHover()
    {
        if (_sidebarLocked || _sidebarHoverOpen)
            return;

        if (IsCursorOnLeftResizeBorder())
            return;

        _sidebarHoverOpen = true;

        AnimateSidebar(SidebarExpandedWidth);

        SetSidebarTextsVisibility(Visibility.Visible);
        SetSidebarButtonsBackground(true);

        SidebarToggleText.SetResourceReference(
            TextBlock.TextProperty,
            "Sidebar_Pin");
    }

    private void CollapseSidebarOnHover()
    {
        _sidebarHoverOpen = false;

        AnimateSidebar(SidebarCollapsedWidth);

        SetSidebarTextsVisibility(Visibility.Collapsed);
        SetSidebarButtonsBackground(false);

        SidebarToggleText.SetResourceReference(
            TextBlock.TextProperty,
            "Sidebar_Expand");
    }

    private bool IsCursorOnLeftResizeBorder()
    {
        var chrome = WindowChrome.GetWindowChrome(this);
        double leftPx = chrome?.ResizeBorderThickness.Left ?? 0;
        if (leftPx <= 0)
            return false;

        GetCursorPos(out PointStruct cursor);

        Point topLeft = PointToScreen(new Point(0, 0));
        Point bottomLeft = PointToScreen(new Point(0, ActualHeight));

        double dpiX = PresentationSource.FromVisual(this)
            ?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;

        double strip = (leftPx + 2) * dpiX;
        double top = Math.Min(topLeft.Y, bottomLeft.Y);
        double bottom = Math.Max(topLeft.Y, bottomLeft.Y);

        return cursor.X >= topLeft.X
            && cursor.X <= topLeft.X + strip
            && cursor.Y >= top
            && cursor.Y <= bottom;
    }

    private void SidebarToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _sidebarLocked = !_sidebarLocked;

        if (_sidebarLocked)
        {
            _sidebarIgnoreHover = false;
            _sidebarHoverOpen = false;

            AnimateSidebar(SidebarExpandedWidth);

            SetSidebarTextsVisibility(Visibility.Visible);
            SetSidebarButtonsBackground(true);

            SidebarToggleText.SetResourceReference(
                TextBlock.TextProperty,
                "Sidebar_Collapse");
        }

        else
        {
            _sidebarIgnoreHover = true;
            _sidebarHoverOpen = false;

            AnimateSidebar(SidebarCollapsedWidth);

            SetSidebarTextsVisibility(Visibility.Collapsed);
            SetSidebarButtonsBackground(false);

            SidebarToggleText.SetResourceReference(
                TextBlock.TextProperty,
                "Sidebar_Expand");

        }
    }

    private void SetSidebarTextsVisibility(Visibility visibility)
    {
        HomeText.Visibility = visibility;
        MethodText.Visibility = visibility;
        GraphText.Visibility = visibility;
        SaveText.Visibility = visibility;
        ViewText.Visibility = visibility;
        SettingsText.Visibility = visibility;
        AboutText.Visibility = visibility;
        ConverterText.Visibility = visibility;
        SidebarToggleText.Visibility = visibility;
    }

    // SIDEBAR ANIMATION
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

    // NAVIGATION
    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(HomeButton);
        NavigateToHomePage();
    }

    private void MethodButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(MethodButton);
        MainFrame.Navigate(new MethodPage(SelectedMethod, SelectedSulfurMethod));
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

    private void ViewButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(ViewButton);
        MainFrame.Navigate(new ViewPage());
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(SettingsButton);
        MainFrame.Navigate(new SettingsPage());
    }

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(AboutButton);
        MainFrame.Navigate(new AboutPage());
    }

    private void ConverterButton_Click(object sender, RoutedEventArgs e)
    {
        SetActiveButton(ConverterButton);
        MainFrame.Navigate(new ConverterPage());
    }

}