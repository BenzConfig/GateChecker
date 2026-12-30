using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Media.Animation;

using GateChecker.Infrastructure;

namespace GateChecker.Pages;

public partial class GraphPage : Page
{
    private static readonly string[] ComponentDisplayOrder =
    [
        "C₆H₁₄",
        "C₃H₈",
        "i-C₄H₁₀",
        "n-C₄H₁₀",
        "i-C₅H₁₂",
        "n-C₅H₁₂",
        "CO₂",
        "C₂H₆",
        "O₂",
        "N₂",
        "CH₄",
        "He",
        "H₂"
     ];

    private static int GetComponentOrderIndex(string formula)
    {
        string normalized = formula switch
        {
            "C₆+" or "C6+" or "C₆H₁₄+" or "C6H14" or "C6H14+" => "C₆H₁₄",
            "C₄H₁₀" or "C4H10" => "n-C₄H₁₀",
            "C₅H₁₂" or "C5H12" => "n-C₅H₁₂",
            "C₃H₈" or "C3H8" => "C₃H₈",
            "CO₂" or "CO2" => "CO₂",
            "C₂H₆" or "C2H6" => "C₂H₆",
            "O₂" or "O2" => "O₂",
            "N₂" or "N2" => "N₂",
            "CH₄" or "CH4" => "CH₄",
            "H₂" or "H2" => "H₂",
            _ => formula
        };

        int index = Array.IndexOf(ComponentDisplayOrder, normalized);
        return index >= 0 ? index : ComponentDisplayOrder.Length;
    }

    private const double MinZoom = 1.0;
    private const double MaxZoom = 8.0;
    private const double WheelZoomStep = 1.18;
    private double _zoomX = 1.0;
    private double _zoomY = 1.0;
    private double _peakGain = 1.0;
    private const double MinPeakGain = 0.2;
    private const double MaxPeakGain = 150.0;
    private const double PeakGainStep = 1.35;
    private bool _isPanning;
    private Point _lastPanPoint;
    private readonly List<TextBlock> _componentLabels = [];
    private const double GraphWidth = 1000;
    private const double GraphHeight = 650;
    private const double BaselineY = 570;
    private const double MaxPeakHeight = 390;
    private const double ExpandedSidebarWidth = 210;
    private const double CollapsedSidebarWidth = 70;
    private bool _rightSidebarLocked = true;
    private const double FullOpacity = 1.0;
    private const double ReducedOpacity = 0.1;
    private readonly Brush _axisBrush = new SolidColorBrush(Color.FromRgb(65, 65, 65));
    private bool _chromatogramDimmed;
    private bool _tolerancesDimmed;
    private bool _validDimmed;
    private bool _invalidDimmed;
    private Path? _chromatogramPath;
    private Path? _minTolerancePath;
    private Path? _maxTolerancePath;
    private readonly List<Path> _validPaths = [];
    private readonly List<Path> _invalidPaths = [];
    private readonly int _totalSlots = CalculationState.IsSulfurActive ? 10 : 14;

    internal static class GraphSidebarState
    {
        public static bool IsExpanded { get; set; } = true;
        public static bool ChromatogramDimmed { get; set; }
        public static bool TolerancesDimmed { get; set; }
        public static bool ValidDimmed { get; set; }
        public static bool InvalidDimmed { get; set; }
    }

    public GraphPage()
    {
        InitializeComponent();
        Loaded += GraphPage_Loaded;
        GraphViewport.SizeChanged += (_, _) => UpdateLabelsTransform(_zoomX, _zoomY);

        _chromatogramDimmed = GraphSidebarState.ChromatogramDimmed;
        _tolerancesDimmed = GraphSidebarState.TolerancesDimmed;
        _validDimmed = GraphSidebarState.ValidDimmed;
        _invalidDimmed = GraphSidebarState.InvalidDimmed;

        _rightSidebarLocked = GraphSidebarState.IsExpanded;
        ApplyRightSidebarState(_rightSidebarLocked, animate: false);
    }

    private void AnalysisPassportButton_Click(object sender, RoutedEventArgs e)
    {
        _chromatogramDimmed = !_chromatogramDimmed;
        GraphSidebarState.ChromatogramDimmed = _chromatogramDimmed;

        if (_chromatogramPath != null)
        {
            _chromatogramPath.Opacity = _chromatogramDimmed ? ReducedOpacity : FullOpacity;
        }
    }

    private void TolerancesButton_Click(object sender, RoutedEventArgs e)
    {
        _tolerancesDimmed = !_tolerancesDimmed;
        GraphSidebarState.TolerancesDimmed = _tolerancesDimmed;
        double opacity = _tolerancesDimmed ? ReducedOpacity : FullOpacity;

        if (_minTolerancePath != null) _minTolerancePath.Opacity = opacity;
        if (_maxTolerancePath != null) _maxTolerancePath.Opacity = opacity;
    }

    private void ValidButton_Click(object sender, RoutedEventArgs e)
    {
        _validDimmed = !_validDimmed;
        GraphSidebarState.ValidDimmed = _validDimmed;
        double opacity = _validDimmed ? ReducedOpacity : FullOpacity;

        foreach (var path in _validPaths)
        {
            path.Opacity = opacity;
        }
    }

    private void InvalidButton_Click(object sender, RoutedEventArgs e)
    {
        _invalidDimmed = !_invalidDimmed;
        GraphSidebarState.InvalidDimmed = _invalidDimmed;
        double opacity = _invalidDimmed ? ReducedOpacity : FullOpacity;

        foreach (var path in _invalidPaths)
        {
            path.Opacity = opacity;
        }
    }

    private void RightSidebarToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _rightSidebarLocked = !_rightSidebarLocked;
        GraphSidebarState.IsExpanded = _rightSidebarLocked;

        ApplyRightSidebarState(_rightSidebarLocked, animate: true);
    }

    private void ApplyRightSidebarState(bool expanded, bool animate)
    {
        if (expanded)
        {
            if (animate)
                AnimateRightSidebar(ExpandedSidebarWidth);
            else
                RightSidebarColumn.Width = new GridLength(ExpandedSidebarWidth, GridUnitType.Pixel);

            RightSidebarMenu.Margin = new Thickness(15, 15, 15, 0);
            if (MethodButton.Parent is StackPanel bottomPanel)
            {
                bottomPanel.Margin = new Thickness(15, 15, 15, 10);
            }

            SetRightSidebarContentVisibility(Visibility.Visible);
            SetRightSidebarIndicators(collapsed: false);
            SetRightSidebarButtonBorders(expanded: true);
            SetRightSidebarButtonsBackground(expanded: true);

            RightSidebarToggleText.SetResourceReference(TextBlock.TextProperty, "Sidebar_Collapse");
        }
        else
        {
            if (animate)
                AnimateRightSidebar(CollapsedSidebarWidth);
            else
                RightSidebarColumn.Width = new GridLength(CollapsedSidebarWidth, GridUnitType.Pixel);

            RightSidebarMenu.Margin = new Thickness(0, 15, 0, 0);
            if (MethodButton.Parent is StackPanel bottomPanel)
            {
                bottomPanel.Margin = new Thickness(0, 15, 0, 10);
            }

            SetRightSidebarContentVisibility(Visibility.Collapsed);
            SetRightSidebarIndicators(collapsed: true);
            SetRightSidebarButtonBorders(expanded: false);
            SetRightSidebarButtonsBackground(expanded: false);

            RightSidebarToggleText.SetResourceReference(TextBlock.TextProperty, "Sidebar_Expand");
        }
    }

    private void SetRightSidebarButtonBorders(bool expanded)
    {
        UpdateButtonBorder(AnalysisPassportButton, "YellowBrush", expanded);
        UpdateButtonBorder(TolerancesButton, "MutedTextBrush", expanded);
        UpdateButtonBorder(ValidButton, "GreenBrush", expanded);
        UpdateButtonBorder(InvalidButton, "RedBrush", expanded);
        UpdateButtonBorder(MethodButton, "MutedTextBrush", expanded);
    }

    private void UpdateButtonBorder(Button button, string brushKey, bool expanded)
    {
        if (expanded)
        {
            button.SetResourceReference(Control.BorderBrushProperty, brushKey);
        }

        else
        {
            button.BorderBrush = Brushes.Transparent;
        }
    }
    
    private void GraphPage_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateSelectedMethodText();
        DrawGraph();
        GraphViewport.Focus();
    }

    private void UpdateSelectedMethodText()
    {
        string methodKey;

        if (Window.GetWindow(this) is MainWindow mainWindow)
        {
            if (HomePagePreference.CurrentPage == HomePageType.SulfurComposition)
            {
                methodKey = mainWindow.SelectedSulfurMethod == "34723"
                    ? "Method_34723"
                    : "Method_53367";
            }
            else
            {
                methodKey = mainWindow.SelectedMethod == "2008"
                    ? "Method_2008"
                    : "Method_2020";
            }
        }
        else
        {
            methodKey = GetMethodResourceKey(CalculationState.ActiveMethod);
        }

        MethodText.SetResourceReference(TextBlock.TextProperty, methodKey);
    }

    private static string GetMethodResourceKey(string? activeMethod)
    {
        if (string.IsNullOrWhiteSpace(activeMethod))
            return "Method_2020";

        if (activeMethod.Contains("34723")) return "Method_34723";
        if (activeMethod.Contains("53367")) return "Method_53367";
        if (activeMethod.Contains("2008")) return "Method_2008";

        return "Method_2020";
    }

    private double CalculatePeakHeight(string formula, decimal? value, decimal maximumOther)
    {
        if (!value.HasValue || value.Value <= 0m)
            return 0;

        if (formula == "CH₄")
            return 700 * _peakGain;

        if (maximumOther <= 0m)
            return 0;

        return Math.Max(0, MaxPeakHeight * (double)(value.Value / maximumOther) * _peakGain);
    }

    private void UpdateZoomBadge()
    {
        bool hasGain = Math.Abs(_peakGain - 1.0) > 0.01;
        bool hasZoom = Math.Abs(_zoomX - 1.0) > 0.01 || Math.Abs(_zoomY - 1.0) > 0.01;

        if (!hasGain && !hasZoom)
        {
            ZoomBadge.Visibility = Visibility.Collapsed;
            return;
        }

        var parts = new List<string>();

        if (hasGain)
            parts.Add($"Y: ×{_peakGain.ToString("0.0", CultureInfo.CurrentCulture)}");

        if (hasZoom)
            parts.Add($"X: ×{_zoomX.ToString("0.0", CultureInfo.CurrentCulture)}");

        ZoomBadgeText.Text = string.Join("    ", parts);
        ZoomBadge.Visibility = Visibility.Visible;
    }

    private void DrawGraph()
    {
        _componentLabels.Clear();

        GraphCanvas.Children.Clear();
        _chromatogramPath = null;
        _minTolerancePath = null;
        _maxTolerancePath = null;
        _validPaths.Clear();
        _invalidPaths.Clear();

        var components = CalculationState.Components
            .Where(component => component.HasValue)
            .OrderBy(component => GetComponentOrderIndex(component.Formula))
            .ThenBy(component => component.Index)
            .ToList();

        if (components.Count == 0)
        {
            EmptyStateText.Visibility = Visibility.Visible;
            return;
        }

        EmptyStateText.Visibility = Visibility.Collapsed;

        DrawBaseline();

        decimal maximumOther = components
            .Where(c => c.Formula != "CH₄")
            .SelectMany(c => new[]
            {
            c.Value,
            c.Maximum ?? 0m,
            c.SampleValue ?? 0m
            })
            .DefaultIfEmpty(0m)
            .Max();

        var mainPeaks = new List<(double CenterX, double Height)>();
        var minPeaks = new List<(double CenterX, double Height)>();
        var maxPeaks = new List<(double CenterX, double Height)>();

        int totalSlots = components.Count;

        for (int i = 0; i < components.Count; i++)
        {
            var component = components[i];
            double centerX = GetPeakPosition(i, totalSlots);

            mainPeaks.Add((centerX, CalculatePeakHeight(component.Formula, component.Value, maximumOther)));
            minPeaks.Add((centerX, CalculatePeakHeight(component.Formula, component.Minimum, maximumOther)));
            maxPeaks.Add((centerX, CalculatePeakHeight(component.Formula, component.Maximum, maximumOther)));
        }

        DrawTolerances(minPeaks, maxPeaks);
        DrawChromatogram(mainPeaks);
        DrawSampleValidationPeaks(components, maximumOther);

        for (int i = 0; i < components.Count; i++)
        {
            double centerX = GetPeakPosition(i, totalSlots);
            DrawComponentLabel(components[i], centerX);
        }
    }

    private void DrawSampleValidationPeaks(List<ComponentConcentration> components, decimal maximumOther)
    {
        int totalSlots = components.Count;

        for (int i = 0; i < components.Count; i++)
        {
            var component = components[i];
            if (!component.SampleValue.HasValue || !component.IsValid.HasValue)
                continue;

            double height = CalculatePeakHeight(component.Formula, component.SampleValue, maximumOther);
            if (height <= 0)
                continue;

            double centerX = GetPeakPosition(i, totalSlots);
            bool isValid = component.IsValid.Value;

            var peakPath = new Path
            {
                Data = BuildIsolatedPeakGeometry(centerX, height),
                StrokeThickness = 1,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Opacity = (isValid ? _validDimmed : _invalidDimmed) ? ReducedOpacity : FullOpacity
            };

            peakPath.SetResourceReference(Shape.StrokeProperty, isValid ? "GreenBrush" : "RedBrush");
            GraphCanvas.Children.Add(peakPath);

            if (isValid)
                _validPaths.Add(peakPath);
            else
                _invalidPaths.Add(peakPath);
        }
    }

    private void DrawBaseline()
    {
        var baseline = new Line
        {
            X1 = 20,
            Y1 = BaselineY,
            X2 = GraphWidth - 20,
            Y2 = BaselineY,
            Stroke = _axisBrush,
            StrokeThickness = 1
        };
        GraphCanvas.Children.Add(baseline);
    }

    private static double GetPeakPosition(int componentIndex, int totalSlots)
    {
        const double left = 55;
        const double right = 945;
        double divisor = Math.Max(1, totalSlots - 1);
        return left + (right - left) * componentIndex / divisor;
    }

    private static StreamGeometry BuildGaussianGeometry(List<(double CenterX, double Height)> peaks)
    {
        var geometry = new StreamGeometry();

        using (StreamGeometryContext context = geometry.Open())
        {
            for (double x = 20; x <= GraphWidth - 20; x += 1)
            {
                double totalHeight = 0;
                foreach (var (centerX, height) in peaks)
                {
                    if (height <= 0) continue;
                    double distance = (x - centerX) / 30.0;
                    totalHeight += height * Math.Exp(-4.5 * Math.Pow(distance, 2));
                }

                double y = BaselineY - totalHeight;

                if (x == 20)
                    context.BeginFigure(new Point(x, y), false, false);
                else
                    context.LineTo(new Point(x, y), true, false);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static StreamGeometry BuildIsolatedPeakGeometry(double centerX, double height)
    {
        var geometry = new StreamGeometry();
        const double halfSpan = 65.0;
        const double threshold = 0.35;

        double startX = Math.Max(20, centerX - halfSpan);
        double endX = Math.Min(GraphWidth - 20, centerX + halfSpan);

        using (StreamGeometryContext context = geometry.Open())
        {
            bool isDrawing = false;

            for (double x = startX; x <= endX; x += 0.5)
            {
                double distance = (x - centerX) / 30.0;
                double totalHeight = height * Math.Exp(-4.5 * Math.Pow(distance, 2));

                if (totalHeight > threshold)
                {
                    double y = BaselineY - totalHeight;
                    if (!isDrawing)
                    {
                        context.BeginFigure(new Point(x, y), false, false);
                        isDrawing = true;
                    }
                    else
                    {
                        context.LineTo(new Point(x, y), true, false);
                    }
                }
                else if (isDrawing)
                {
                    isDrawing = false;
                }
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private void GraphViewport_KeyDown(object sender, KeyEventArgs e)
    {
        Point center = new Point(GraphViewport.ActualWidth / 2.0, GraphViewport.ActualHeight / 2.0);

        switch (e.Key)
        {
            case Key.Up:
                _peakGain = Math.Clamp(_peakGain * PeakGainStep, MinPeakGain, MaxPeakGain);
                DrawGraph();
                UpdateZoomBadge();
                e.Handled = true;
                break;

            case Key.Down:
                _peakGain = Math.Clamp(_peakGain / PeakGainStep, MinPeakGain, MaxPeakGain);
                DrawGraph();
                UpdateZoomBadge();
                e.Handled = true;
                break;


            case Key.Right:
                ApplyZoom(_zoomX * WheelZoomStep, _zoomY, center, animate: false);
                e.Handled = true;
                break;

            case Key.Left:
                ApplyZoom(_zoomX / WheelZoomStep, _zoomY, center, animate: false);
                e.Handled = true;
                break;

            case Key.Escape:
                if (_zoomX > MinZoom || _zoomY > MinZoom || Math.Abs(_peakGain - 1.0) > 0.001)
                {
                    ResetZoomAnimated();
                    e.Handled = true;
                }
                break;

        }
    }

    private void GraphViewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            GraphViewport.ReleaseMouseCapture();
            GraphViewport.Cursor = Cursors.Arrow;
        }
    }

    private void GraphViewport_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        GraphViewport.Focus();
        double factor = e.Delta > 0 ? WheelZoomStep : 1.0 / WheelZoomStep;
        Point cursor = e.GetPosition(GraphViewport);
        ApplyZoom(_zoomX * factor, _zoomY * factor, cursor, animate: false);
        e.Handled = true;
    }

    private void GraphViewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        GraphViewport.Focus();

        if (e.ClickCount == 2)
        {
            ResetZoomAnimated();
            e.Handled = true;
            return;
        }

        if (_zoomX > 1.0 || _zoomY > 1.0)
        {
            _isPanning = true;
            _lastPanPoint = e.GetPosition(GraphViewport);
            GraphViewport.CaptureMouse();
            GraphViewport.Cursor = Cursors.SizeAll;
        }
    }

    private void GraphViewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning)
            return;

        Point currentPoint = e.GetPosition(GraphViewport);
        Vector delta = currentPoint - _lastPanPoint;
        _lastPanPoint = currentPoint;

        SetTranslation(
            GraphTranslateTransform.X + delta.X,
            GraphTranslateTransform.Y + delta.Y,
            animate: false);
    }

    private void ApplyZoom(double targetZoomX, double targetZoomY, Point focalPoint, bool animate)
    {
        GraphScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        GraphScaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        GraphTranslateTransform.BeginAnimation(TranslateTransform.XProperty, null);
        GraphTranslateTransform.BeginAnimation(TranslateTransform.YProperty, null);

        double newZoomX = Math.Clamp(targetZoomX, MinZoom, MaxZoom);
        double newZoomY = Math.Clamp(targetZoomY, MinZoom, MaxZoom);

        if (Math.Abs(newZoomX - _zoomX) < 0.0001 && Math.Abs(newZoomY - _zoomY) < 0.0001)
            return;

        double ratioX = newZoomX / _zoomX;
        double ratioY = newZoomY / _zoomY;

        double rawX = focalPoint.X - (focalPoint.X - GraphTranslateTransform.X) * ratioX;
        double rawY = focalPoint.Y - (focalPoint.Y - GraphTranslateTransform.Y) * ratioY;

        _zoomX = newZoomX;
        _zoomY = newZoomY;

        Point clamped = ClampTranslation(rawX, rawY, newZoomX, newZoomY);

        if (animate)
        {
            var duration = TimeSpan.FromMilliseconds(160);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            GraphScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(newZoomX, duration) { EasingFunction = ease });
            GraphScaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(newZoomY, duration) { EasingFunction = ease });
            GraphTranslateTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(clamped.X, duration) { EasingFunction = ease });
            GraphTranslateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(clamped.Y, duration) { EasingFunction = ease });
        }

        else
        {
            GraphScaleTransform.ScaleX = newZoomX;
            GraphScaleTransform.ScaleY = newZoomY;
            GraphTranslateTransform.X = clamped.X;
            GraphTranslateTransform.Y = clamped.Y;
        }

        UpdateZoomBadge();
        UpdateLabelsTransform(newZoomX, newZoomY);
    }

    private void SetTranslation(double rawX, double rawY, bool animate)
    {
        GraphTranslateTransform.BeginAnimation(TranslateTransform.XProperty, null);
        GraphTranslateTransform.BeginAnimation(TranslateTransform.YProperty, null);

        Point clamped = ClampTranslation(rawX, rawY, _zoomX, _zoomY);

        if (animate)
        {
            var duration = TimeSpan.FromMilliseconds(140);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            GraphTranslateTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(clamped.X, duration) { EasingFunction = ease });
            GraphTranslateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(clamped.Y, duration) { EasingFunction = ease });
        }
        else
        {
            GraphTranslateTransform.X = clamped.X;
            GraphTranslateTransform.Y = clamped.Y;
        }
    }

    private void ResetZoomAnimated()
    {
        _zoomX = MinZoom;
        _zoomY = MinZoom;

        if (Math.Abs(_peakGain - 1.0) > 0.001)
        {
            _peakGain = 1.0;
            DrawGraph();
        }

        var duration = TimeSpan.FromMilliseconds(240);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        GraphScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(MinZoom, duration) { EasingFunction = ease });
        GraphScaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(MinZoom, duration) { EasingFunction = ease });
        GraphTranslateTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        GraphTranslateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });

        UpdateZoomBadge();
        UpdateLabelsTransform(MinZoom, MinZoom);
    }

    private void ZoomBadge_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ResetZoomAnimated();
        GraphViewport.Focus();
        e.Handled = true;
    }

    private Point ClampTranslation(double x, double y, double zoomX, double zoomY)
    {
        double width = GraphViewport.ActualWidth;
        double height = GraphViewport.ActualHeight;

        if (width <= 0 || height <= 0)
            return new Point(0, 0);

        double minX = zoomX <= 1.0 ? 0 : width * (1.0 - zoomX);
        double minY = zoomY <= 1.0 ? 0 : height * (1.0 - zoomY);

        return new Point(
            Math.Clamp(x, minX, 0),
            Math.Clamp(y, minY, 0));
    }

    private void DrawTolerances(List<(double CenterX, double Height)> minPeaks, List<(double CenterX, double Height)> maxPeaks)
    {
        double opacity = _tolerancesDimmed ? ReducedOpacity : FullOpacity;

        if (minPeaks.Any(p => p.Height > 0))
        {
            _minTolerancePath = new Path
            {
                Data = BuildGaussianGeometry(minPeaks),
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 1, 2 },
                Opacity = opacity
            };
            _minTolerancePath.SetResourceReference(Shape.StrokeProperty, "MutedTextBrush");
            GraphCanvas.Children.Add(_minTolerancePath);
        }

        if (maxPeaks.Any(p => p.Height > 0))
        {
            _maxTolerancePath = new Path
            {
                Data = BuildGaussianGeometry(maxPeaks),
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 1, 2 },
                Opacity = opacity
            };
            _maxTolerancePath.SetResourceReference(Shape.StrokeProperty, "MutedTextBrush");
            GraphCanvas.Children.Add(_maxTolerancePath);
        }
    }

    private void DrawChromatogram(List<(double CenterX, double Height)> peaks)
    {
        _chromatogramPath = new Path
        {
            Data = BuildGaussianGeometry(peaks),
            StrokeThickness = 1,
            Opacity = _chromatogramDimmed ? ReducedOpacity : FullOpacity
        };
        _chromatogramPath.SetResourceReference(Shape.StrokeProperty, "YellowBrush");
        GraphCanvas.Children.Add(_chromatogramPath);
    }

    private void DrawComponentLabel(ComponentConcentration component, double centerX)
    {
        string concentration = component.Value.ToString("0.####", CultureInfo.CurrentCulture);
        string unitKey = CalculationState.IsSulfurActive ? "Graph_Unit_Sulfur" : "Graph_Unit_Mol";

        var unitRun = new System.Windows.Documents.Run();
        unitRun.SetResourceReference(System.Windows.Documents.Run.TextProperty, unitKey);

        var label = new TextBlock
        {
            Width = 90,
            TextAlignment = TextAlignment.Center,
            FontFamily = (FontFamily)FindResource("AppFontFamily"),
            FontSize = 10,
            RenderTransformOrigin = new Point(0.5, 0),
            RenderTransform = new ScaleTransform(1.0 / _zoomX, 1.0 / _zoomY)
        };

        label.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

        label.Inlines.Add(new System.Windows.Documents.Run($"{component.Formula}\n{concentration} "));
        label.Inlines.Add(unitRun);

        Canvas.SetLeft(label, centerX - 45);
        Canvas.SetTop(label, BaselineY + 8);

        GraphCanvas.Children.Add(label);
        _componentLabels.Add(label);
    }

    private void UpdateLabelsTransform(double zoomX, double zoomY)
    {
        double scaleX = 1.0 / zoomX;
        double scaleY = 1.0 / zoomY;

        foreach (var label in _componentLabels)
        {
            if (label.RenderTransform is ScaleTransform st)
            {
                st.ScaleX = scaleX;
                st.ScaleY = scaleY;
            }
        }
    }

    private void SetRightSidebarButtonsBackground(bool expanded)
    {
        if (expanded)
        {
            Style menuButtonStyle = (Style)FindResource("MenuButtonStyle");

            AnalysisPassportButton.Style = menuButtonStyle;
            TolerancesButton.Style = menuButtonStyle;
            ValidButton.Style = menuButtonStyle;
            InvalidButton.Style = menuButtonStyle;
            MethodButton.Style = menuButtonStyle;
            RightSidebarToggleButton.Style = menuButtonStyle;

            AnalysisPassportButton.Margin = new Thickness(0, 0, 0, 2);
            TolerancesButton.Margin = new Thickness(0, 10, 0, 2);
            ValidButton.Margin = new Thickness(0, 10, 0, 2);
            InvalidButton.Margin = new Thickness(0, 10, 0, 2);
            MethodButton.Margin = new Thickness(0, 0, 0, 10);
            RightSidebarToggleButton.Margin = new Thickness(0, 0, 0, 0);

            AnalysisPassportButton.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
            TolerancesButton.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
            ValidButton.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
            InvalidButton.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
            MethodButton.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
            RightSidebarToggleButton.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");

            AnalysisPassportButton.Cursor = Cursors.Hand;
            TolerancesButton.Cursor = Cursors.Hand;
            ValidButton.Cursor = Cursors.Hand;
            InvalidButton.Cursor = Cursors.Hand;
            MethodButton.Cursor = Cursors.Hand;
            RightSidebarToggleButton.Cursor = Cursors.Hand;
        }

        else
        {
            Style flatStyle = new Style(typeof(Button));

            flatStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            flatStyle.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
            flatStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            flatStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            flatStyle.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 5)));
            flatStyle.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));

            ControlTemplate emptyTemplate = new ControlTemplate(typeof(Button));
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
            emptyTemplate.VisualTree = presenter;

            flatStyle.Setters.Add(new Setter(Control.TemplateProperty, emptyTemplate));

            AnalysisPassportButton.Style = flatStyle;
            TolerancesButton.Style = flatStyle;
            ValidButton.Style = flatStyle;
            InvalidButton.Style = flatStyle;
            MethodButton.Style = flatStyle;
            RightSidebarToggleButton.Style = flatStyle;
        }
    }

    private void AnimateRightSidebar(double targetWidth)
    {
        var animation = new MainWindow.GridLengthAnimation
        {
            From = new GridLength(RightSidebarColumn.ActualWidth, GridUnitType.Pixel),
            To = new GridLength(targetWidth, GridUnitType.Pixel),
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        RightSidebarColumn.BeginAnimation(ColumnDefinition.WidthProperty, animation);
    }

    private void SetRightSidebarIndicators(bool collapsed)
    {
        UpdateIndicator(AnalysisPassportIndicator, collapsed);
        UpdateIndicator(TolerancesIndicator, collapsed);
        UpdateIndicator(ValidIndicator, collapsed);
        UpdateIndicator(InvalidIndicator, collapsed);
        UpdateIndicator(MethodIndicator, collapsed);

        if (MethodButton.Content is Grid methodGrid && methodGrid.ColumnDefinitions.Count > 0)
        {
            if (collapsed)
            {
                methodGrid.ColumnDefinitions[0].Width = new GridLength(0);
                Grid.SetColumn(MethodIndicator, 0);
                Grid.SetColumnSpan(MethodIndicator, 2);
                MethodIndicator.HorizontalAlignment = HorizontalAlignment.Center;
            }
            else
            {
                methodGrid.ColumnDefinitions[0].Width = GridLength.Auto;
                Grid.SetColumn(MethodIndicator, 0);
                Grid.SetColumnSpan(MethodIndicator, 1);
                MethodIndicator.HorizontalAlignment = HorizontalAlignment.Center;
            }
        }

        if (CollapseIcon != null && RightSidebarToggleButton.Content is Grid toggleGrid && toggleGrid.ColumnDefinitions.Count > 0)
        {
            if (collapsed)
            {
                toggleGrid.ColumnDefinitions[0].Width = new GridLength(0);
                Grid.SetColumn(CollapseIcon, 0);
                Grid.SetColumnSpan(CollapseIcon, 2);
                CollapseIcon.HorizontalAlignment = HorizontalAlignment.Center;
            }
            else
            {
                toggleGrid.ColumnDefinitions[0].Width = new GridLength(28);
                Grid.SetColumn(CollapseIcon, 0);
                Grid.SetColumnSpan(CollapseIcon, 1);
                CollapseIcon.HorizontalAlignment = HorizontalAlignment.Center;
            }
        }
    }

    private static void UpdateIndicator(Border indicator, bool collapsed)
    {
        if (collapsed)
        {
            indicator.Width = 24;
            indicator.Height = 24;
            indicator.CornerRadius = new CornerRadius(6);
            indicator.Visibility = Visibility.Visible;

            Grid.SetColumn(indicator, 0);
            Grid.SetColumnSpan(indicator, 2);
            indicator.HorizontalAlignment = HorizontalAlignment.Center;
            indicator.VerticalAlignment = VerticalAlignment.Center;
        }
        else
        {
            indicator.Visibility = Visibility.Collapsed;
        }
    }

    private void SetRightSidebarContentVisibility(Visibility visibility)
    {
        AnalysisPassportText.Visibility = visibility;
        TolerancesText.Visibility = visibility;
        ValidText.Visibility = visibility;
        InvalidText.Visibility = visibility;
        MethodText.Visibility = visibility;

        if (RightSidebarToggleText != null)
        {
            RightSidebarToggleText.Visibility = visibility;
        }
    }
}