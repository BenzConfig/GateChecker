using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace GateChecker.Pages;

public partial class ViewPage : Page
{
    private const double ExpandedSidebarWidth = 230;
    private const double CollapsedSidebarWidth = 70;

    private readonly string _pdfFolder;
    private bool _rightSidebarLocked = true;
    private int _selectedDocumentIndex = 1;

    public ViewPage()
    {
        InitializeComponent();

        _pdfFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Documents");

        Loaded += ViewPage_Loaded;

        SetRightSidebarContentVisibility(Visibility.Visible);
        SetRightSidebarIndicators(collapsed: false);
        UpdateSelectedDocumentState(_selectedDocumentIndex);
        SetRightSidebarButtonsBackground(expanded: true);
    }

    private async void ViewPage_Loaded(object sender, RoutedEventArgs e)
    {
        await PdfViewer.EnsureCoreWebView2Async();
        LoadPdf("Document1.pdf");
    }

    private void SelectDocument(int index, string fileName)
    {
        _selectedDocumentIndex = index;
        UpdateSelectedDocumentState(index);
        LoadPdf(fileName);
    }

    private void UpdateSelectedDocumentState(int selectedIndex)
    {
        Button[] buttons = { Document1Button, Document2Button, Document3Button, Document4Button, Document5Button };
        Border[] indicators = { Document1Indicator, Document2Indicator, Document3Indicator, Document4Indicator, Document5Indicator };

        for (int i = 0; i < buttons.Length; i++)
        {
            bool isSelected = (i + 1) == selectedIndex;
            string brushKey = isSelected ? "GreenBrush" : "MutedTextBrush";

            indicators[i].SetResourceReference(Border.BackgroundProperty, brushKey);

            if (_rightSidebarLocked)
            {
                buttons[i].SetResourceReference(Control.BorderBrushProperty, brushKey);
            }
            else
            {
                buttons[i].BorderBrush = Brushes.Transparent;
            }
        }
    }

    private void RightSidebarToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _rightSidebarLocked = !_rightSidebarLocked;

        if (_rightSidebarLocked)
        {
            AnimateRightSidebar(ExpandedSidebarWidth);

            RightSidebarMenu.Margin = new Thickness(15, 15, 15, 0);
            RightSidebarBottom.Margin = new Thickness(15, 15, 15, 10);

            SetRightSidebarContentVisibility(Visibility.Visible);
            SetRightSidebarIndicators(collapsed: false);
            UpdateSelectedDocumentState(_selectedDocumentIndex);
            SetRightSidebarButtonsBackground(expanded: true);

            RightSidebarToggleText.SetResourceReference(TextBlock.TextProperty, "Sidebar_Collapse");
        }
        else
        {
            AnimateRightSidebar(CollapsedSidebarWidth);

            RightSidebarMenu.Margin = new Thickness(0, 15, 0, 0);
            RightSidebarBottom.Margin = new Thickness(0, 15, 0, 10);

            SetRightSidebarContentVisibility(Visibility.Collapsed);
            SetRightSidebarIndicators(collapsed: true);
            UpdateSelectedDocumentState(_selectedDocumentIndex);
            SetRightSidebarButtonsBackground(expanded: false);

            RightSidebarToggleText.SetResourceReference(TextBlock.TextProperty, "Sidebar_Expand");
        }
    }

    private void SetRightSidebarButtonsBackground(bool expanded)
    {
        Button[] docButtons = { Document1Button, Document2Button, Document3Button, Document4Button, Document5Button };

        if (expanded)
        {
            Style menuButtonStyle = (Style)FindResource("MenuButtonStyle");

            foreach (var btn in docButtons)
            {
                btn.Style = menuButtonStyle;
                btn.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
                btn.Cursor = Cursors.Hand;
            }

            RightSidebarToggleButton.Style = menuButtonStyle;
            RightSidebarToggleButton.SetResourceReference(Control.BackgroundProperty, "MenuButtonBrush");
            RightSidebarToggleButton.Cursor = Cursors.Hand;

            Document1Button.Margin = new Thickness(0, 0, 0, 2);
            Document2Button.Margin = new Thickness(0, 10, 0, 2);
            Document3Button.Margin = new Thickness(0, 10, 0, 2);
            Document4Button.Margin = new Thickness(0, 10, 0, 2);
            Document5Button.Margin = new Thickness(0, 10, 0, 2);
            RightSidebarToggleButton.Margin = new Thickness(0, 0, 0, 0);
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
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);

            border.AppendChild(presenter);
            emptyTemplate.VisualTree = border;
            flatStyle.Setters.Add(new Setter(Control.TemplateProperty, emptyTemplate));

            foreach (var btn in docButtons)
            {
                btn.ClearValue(FrameworkElement.MarginProperty);
                btn.Style = flatStyle;
            }

            RightSidebarToggleButton.ClearValue(FrameworkElement.MarginProperty);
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
        Border[] indicators = { Document1Indicator, Document2Indicator, Document3Indicator, Document4Indicator, Document5Indicator };

        foreach (var indicator in indicators)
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

        UpdateSidebarTooltips(collapsed);
    }

    private void UpdateSidebarTooltips(bool collapsed)
    {
        Button[] buttons = { Document1Button, Document2Button, Document3Button, Document4Button, Document5Button };
        TextBlock[] texts = { Document1Text, Document2Text, Document3Text, Document4Text, Document5Text };

        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].ToolTip = collapsed ? texts[i].Text : null;
        }

        RightSidebarToggleButton.ToolTip = collapsed ? RightSidebarToggleText.Text : null;
    }

    private void SetRightSidebarContentVisibility(Visibility visibility)
    {
        Document1Text.Visibility = visibility;
        Document2Text.Visibility = visibility;
        Document3Text.Visibility = visibility;
        Document4Text.Visibility = visibility;
        Document5Text.Visibility = visibility;

        if (RightSidebarToggleText != null)
        {
            RightSidebarToggleText.Visibility = visibility;
        }
    }

    private void Document1Button_Click(object sender, RoutedEventArgs e) => SelectDocument(1, "Document1.pdf");
    private void Document2Button_Click(object sender, RoutedEventArgs e) => SelectDocument(2, "Document2.pdf");
    private void Document3Button_Click(object sender, RoutedEventArgs e) => SelectDocument(3, "Document3.pdf");
    private void Document4Button_Click(object sender, RoutedEventArgs e) => SelectDocument(4, "Document4.pdf");
    private void Document5Button_Click(object sender, RoutedEventArgs e) => SelectDocument(5, "Document5.pdf");

    private void LoadPdf(string fileName)
    {
        if (PdfViewer.CoreWebView2 == null)
            return;

        string filePath = Path.Combine(_pdfFolder, fileName);

        if (!File.Exists(filePath))
        {
            PdfViewer.CoreWebView2.NavigateToString(
                """
                <!DOCTYPE html>
                <html>
                <head>
                    <meta charset="UTF-8">
                    <style>
                        html, body {
                            width: 100%;
                            height: 100%;
                            margin: 0;
                            background: #111111;
                            color: #777777;
                            font-family: "Manrope", sans-serif;
                        }
                        body {
                            display: flex;
                            align-items: center;
                            justify-content: center;
                        }
                        .message {
                            text-align: center;
                            font-size: 15px;
                        }
                    </style>
                </head>
                <body>
                    <div class="message">
                        PDF-файл не найден
                    </div>
                </body>
                </html>
                """);
            return;
        }

        string pdfUri = new Uri(filePath).AbsoluteUri;
        PdfViewer.CoreWebView2.Navigate(pdfUri);
    }
}
