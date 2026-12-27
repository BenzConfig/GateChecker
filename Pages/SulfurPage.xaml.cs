using System;
using System.Globalization;
using System.Linq;
using System.Media;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

using GateChecker.Infrastructure;

namespace GateChecker.Pages;

public partial class SulfurPage : Page
{
    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.V)
        {
            if (e.OriginalSource is TextBox targetTextBox)
            {
                int index = Array.IndexOf(_analysisInputs, targetTextBox);
                if (index != -1)
                {
                    e.Handled = true;
                    InsertExcelData(_analysisInputs, index);
                    return;
                }

                index = Array.IndexOf(_sampleInputs, targetTextBox);
                if (index != -1)
                {
                    e.Handled = true;
                    InsertExcelData(_sampleInputs, index);
                    return;
                }
            }
        }

        // 1. Хоткей расчёта на Enter
        if (e.Key == Key.Enter)
        {
            if (Keyboard.FocusedElement == ClearButton)
                return;

            e.Handled = true;
            CalculateButton_Click(CalculateButton, new RoutedEventArgs());
            return;
        }

        // 2. Навигация стрелками (работает, только если фокус в одном из TextBox таблицы)
        if (Keyboard.FocusedElement is not TextBox currentBox)
            return;

        int rowIndex = Array.IndexOf(_analysisInputs, currentBox);
        bool isAnalysisCol = rowIndex != -1;

        if (!isAnalysisCol)
        {
            rowIndex = Array.IndexOf(_sampleInputs, currentBox);
            if (rowIndex == -1) return; // Фокус в каком-то постороннем TextBox
        }

        TextBox? targetBox = null;

        switch (e.Key)
        {
            case Key.Up:
                if (rowIndex > 0)
                    targetBox = isAnalysisCol ? _analysisInputs[rowIndex - 1] : _sampleInputs[rowIndex - 1];
                break;

            case Key.Down:
                if (rowIndex < _analysisInputs.Length - 1)
                    targetBox = isAnalysisCol ? _analysisInputs[rowIndex + 1] : _sampleInputs[rowIndex + 1];
                break;

            case Key.Right:
                // Переходим в правый столбец, только если курсор в самом конце текста (или выделен весь текст)
                if (isAnalysisCol && (currentBox.CaretIndex == currentBox.Text.Length || currentBox.SelectionLength == currentBox.Text.Length))
                    targetBox = _sampleInputs[rowIndex];
                break;

            case Key.Left:
                // Переходим в левый столбец, только если курсор в самом начале текста (или выделен весь текст)
                if (!isAnalysisCol && (currentBox.CaretIndex == 0 || currentBox.SelectionLength == currentBox.Text.Length))
                    targetBox = _analysisInputs[rowIndex];
                break;
        }

        if (targetBox != null)
        {
            e.Handled = true;
            targetBox.Focus();
            targetBox.SelectAll(); // Удобно: при переходе сразу выделяет старое значение для быстрой перезаписи
        }
    }

    private static readonly string[] ComponentFormulas =
    [
        "H₂S", "CH₃SH", "C₂H₅SH", "C₃H₇SH", "i-C₃H₇SH",
            "C₄H₉SH", "sec-C₄H₉SH", "tert-C₄H₉SH", "i-C₄H₉SH", "COS"
    ];

    private const int ComponentCount = 10;
    private readonly TextBox?[] _analysisInputs = new TextBox?[ComponentCount];
    private readonly TextBox?[] _sampleInputs = new TextBox?[ComponentCount];
    private readonly TextBlock?[] _minimumValues = new TextBlock?[ComponentCount];
    private readonly TextBlock?[] _maximumValues = new TextBlock?[ComponentCount];
    private readonly Border?[] _validityCells = new Border?[ComponentCount];

    private readonly TextBlock?[] _validityTexts = new TextBlock?[ComponentCount];

    private readonly decimal?[] _calculatedMin = new decimal?[ComponentCount];

    private readonly decimal?[] _calculatedMax = new decimal?[ComponentCount];

    private readonly Brush?[] _originalInputForegrounds = new Brush?[ComponentCount];

    private readonly Brush?[] _originalValidityBorders = new Brush?[ComponentCount];

    private readonly Thickness[] _originalValidityThicknesses = new Thickness[ComponentCount];

    private readonly Brush?[] _originalValidityBackgrounds = new Brush?[ComponentCount];

    private readonly DispatcherTimer?[] _sampleValidationTimers = new DispatcherTimer?[ComponentCount];

    private string _currentMethod = "53367";

    private static readonly Brush ErrorForeground = new SolidColorBrush(Color.FromRgb(220, 83, 83));

    private static readonly Brush ValidForeground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4ED17E"));

    private readonly DispatcherTimer _warningTimer = new() {Interval = TimeSpan.FromSeconds(5)};

    public SulfurPage(string selectedMethod = "53367")
    {
        InitializeComponent();

        InitializeCells();
        UpdateSelectedMethod(selectedMethod);

        PreviewKeyDown += SulfurPage_PreviewKeyDown;
        _warningTimer.Tick += (_, _) => HideWarning();
    }

    public void UpdateSelectedMethod(string method)
    {
        _currentMethod = method == "34723" ? "34723" : "53367";
        SelectedMethodText.Text = _currentMethod == "34723"
            ? "34723-2021"
            : "53367-2009";
    }

    private void InitializeCells()
    {
        for (int i = 0; i < ComponentCount; i++)
        {
            int row = i + 1;
            int index = i;

            // Колонка 1: Паспорт анализа
            _analysisInputs[i] = DataTableGrid.Children
                .OfType<TextBox>()
                .FirstOrDefault(tb => Grid.GetRow(tb) == row && Grid.GetColumn(tb) == 1);

            if (_analysisInputs[i] != null)
            {
                _originalInputForegrounds[i] = _analysisInputs[i]!.Foreground;
                _analysisInputs[i]!.TextChanged += (_, _) => OnAnalysisInputChanged(index);
            }

            // Колонка 2: Минимум
            var minCell = FindCell(row, 2);
            if (minCell != null)
            {
                _minimumValues[i] = CreateCellTextBlock();
                minCell.Child = _minimumValues[i];
            }

            // Колонка 3: Максимум
            var maxCell = FindCell(row, 3);
            if (maxCell != null)
            {
                _maximumValues[i] = CreateCellTextBlock();
                maxCell.Child = _maximumValues[i];
            }

            // Колонка 4: Паспорт образца
            _sampleInputs[i] = DataTableGrid.Children
                .OfType<TextBox>()
                .FirstOrDefault(tb => Grid.GetRow(tb) == row && Grid.GetColumn(tb) == 4);

            if (_sampleInputs[i] != null)
            {
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    ValidateSampleRow(index);
                };
                _sampleValidationTimers[i] = timer;

                _sampleInputs[i]!.TextChanged += (_, _) => OnSampleInputChanged(index);
                _sampleInputs[i]!.LostFocus += (_, _) =>
                {
                    _sampleValidationTimers[index]?.Stop();
                    ValidateSampleRow(index);
                };
            }


            // Колонка 5: Валидность
            _validityCells[i] = FindCell(row, 5);
            if (_validityCells[i] != null)
            {
                _originalValidityBorders[i] = _validityCells[i]!.BorderBrush;
                _originalValidityThicknesses[i] = _validityCells[i]!.BorderThickness;
                _originalValidityBackgrounds[i] = _validityCells[i]!.Background;

                _validityTexts[i] = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    FontFamily = new FontFamily("Manrope"),
                    FontSize = 14,
                    FontWeight = FontWeights.Medium
                };

                _validityTexts[i]!.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                _validityCells[i]!.Child = _validityTexts[i];
            }
        }
    }

    private void OnSampleInputChanged(int index)
    {
        ClearValidityCell(index);


        if (_sampleValidationTimers[index] != null)
        {
            _sampleValidationTimers[index]!.Stop();
            _sampleValidationTimers[index]!.Start();
        }
    }

    private Border? FindCell(int row, int column)
    {
        return DataTableGrid.Children
            .OfType<Border>()
            .FirstOrDefault(b =>
                Grid.GetRow(b) == row &&
                Grid.GetColumn(b) == column &&
                Grid.GetRowSpan(b) == 1 &&
                Grid.GetColumnSpan(b) == 1);
    }

    private string GetComponentDisplayName(int index)
    {
        int row = index + 1;

        var nameCell = DataTableGrid.Children
            .OfType<Border>()
            .FirstOrDefault(b =>
                Grid.GetRow(b) == row &&
                Grid.GetColumn(b) == 0 &&
                Grid.GetRowSpan(b) == 1);

        if (nameCell?.Child is Panel panel)
        {
            var nameTextBlock = panel.Children.OfType<TextBlock>().FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(nameTextBlock?.Text))
                return nameTextBlock.Text;
        }

        return $"Компонент {row}";
    }

    private static TextBlock CreateCellTextBlock()
    {
        var tb = new TextBlock
        {
            Margin = new Thickness(8, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            FontFamily = new FontFamily("Manrope"),
            FontSize = 14
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        return tb;
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var textBox in DataTableGrid.Children.OfType<TextBox>())
        {
            // ClearErrorState(textBox);
            textBox.Text = string.Empty;
        }
    }

    private void OnAnalysisInputChanged(int index)
    {
        if (_analysisInputs[index] != null)
            _analysisInputs[index]!.SetResourceReference(Control.ForegroundProperty, "TextBrush");

        _calculatedMin[index] = null;
        _calculatedMax[index] = null;

        if (_minimumValues[index] != null)
            _minimumValues[index]!.Text = string.Empty;

        if (_maximumValues[index] != null)
            _maximumValues[index]!.Text = string.Empty;

        ClearValidityCell(index);
    }

    private void CalculateButton_Click(object sender, RoutedEventArgs e)
    {
        var invalidComponents = new System.Collections.Generic.List<string>();
        var graphComponents = new System.Collections.Generic.List<ComponentConcentration>();

        for (int i = 0; i < ComponentCount; i++)
        {
            TextBox? input = _analysisInputs[i];
            if (input == null)
                continue;

            input.SetResourceReference(Control.ForegroundProperty, "TextBrush");

            string raw = input.Text.Trim();
            string displayName = GetComponentDisplayName(i);

            decimal? sampleVal = null;
            string sampleRaw = _sampleInputs[i]?.Text.Trim() ?? string.Empty;
            if (!string.IsNullOrEmpty(sampleRaw) && TryParseDecimal(sampleRaw, out decimal parsedSample))
            {
                sampleVal = parsedSample;
            }

            if (string.IsNullOrEmpty(raw))
            {
                ClearRowResults(i);
                graphComponents.Add(new ComponentConcentration(
                    i, displayName, ComponentFormulas[i], 0m, null, null, sampleVal, null, HasValue: false));
                continue;
            }

            if (!TryParseDecimal(raw, out decimal c) ||
                !TryCalculateSulfurRange(i, c, _currentMethod, out decimal min, out decimal max))
            {
                input.SetResourceReference(Control.ForegroundProperty, "RedBrush");

                ClearRowResults(i);
                invalidComponents.Add(displayName);
                graphComponents.Add(new ComponentConcentration(
                    i, displayName, ComponentFormulas[i], 0m, null, null, sampleVal, null, HasValue: false));
                continue;
            }

            _calculatedMin[i] = min;
            _calculatedMax[i] = max;

            _minimumValues[i]!.Text = FormatValue(min);
            _maximumValues[i]!.Text = FormatValue(max);

            ValidateSampleRow(i);

            bool? isValid = sampleVal.HasValue ? (sampleVal.Value >= min && sampleVal.Value <= max) : null;

            graphComponents.Add(new ComponentConcentration(
                i,
                displayName,
                ComponentFormulas[i],
                c,
                min,
                max,
                sampleVal,
                isValid,
                HasValue: true));
        }

        if (invalidComponents.Count > 0)
        {
            string baseMessage = TryFindResource("Gost_Error") as string ?? "Значение не соответствует ГОСТ";
            string componentsList = string.Join(Environment.NewLine, invalidComponents);
            ShowWarning($"{baseMessage}:{Environment.NewLine}{componentsList}");
        }
        else
        {
            HideWarning();
        }

        string gostFullName = _currentMethod == "34723" ? "ГОСТ 34723-2021" : "ГОСТ 53367-2009";
        CalculationState.Update(graphComponents, isSulfur: true, method: gostFullName);
    }

    private void ValidateSampleRow(int index)
    {
        if (_calculatedMin[index] is not decimal min || _calculatedMax[index] is not decimal max)
        {
            ClearValidityCell(index);
            CalculationState.UpdateSampleValidation(index, null, null);
            return;
        }

        string sampleRaw = _sampleInputs[index]?.Text.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(sampleRaw))
        {
            ClearValidityCell(index);
            CalculationState.UpdateSampleValidation(index, null, null);
            return;
        }

        if (!TryParseDecimal(sampleRaw, out decimal sampleValue))
        {
            SetValidityAppearance(index, isValid: false);
            CalculationState.UpdateSampleValidation(index, null, false);
            return;
        }

        bool isValid = sampleValue >= min && sampleValue <= max;
        SetValidityAppearance(index, isValid);
        CalculationState.UpdateSampleValidation(index, sampleValue, isValid);
    }

    private void SetValidityAppearance(int index, bool isValid)
    {
        TextBlock? text = _validityTexts[index];
        if (text == null)
            return;

        text.SetResourceReference(TextBlock.ForegroundProperty, isValid
            ? "GreenBrush" 
            : "RedBrush");
        text.SetResourceReference(TextBlock.TextProperty, isValid
            ? "Home_Valid"
            : "Home_Invalid");
    }

    private void ClearValidityCell(int index)
    {
        TextBlock? text = _validityTexts[index];
        if (text == null)
            return;

        text.ClearValue(TextBlock.TextProperty);
        text.Text = string.Empty;
    }


    private void ClearRowResults(int index)
    {
        _sampleValidationTimers[index]?.Stop();
        _calculatedMin[index] = null;
        _calculatedMax[index] = null;

        if (_minimumValues[index] != null)
            _minimumValues[index]!.Text = string.Empty;
        if (_maximumValues[index] != null)
            _maximumValues[index]!.Text = string.Empty;
        ClearValidityCell(index);
    }

    private static bool TryCalculateSulfurRange(
    int componentIndex,
    decimal c,
    string method,
    out decimal minimum,
    out decimal maximum)
    {
        minimum = 0m;
        maximum = 0m;
        decimal uncertaintyPercent;
        if (method == "53367")
        {
            // ГОСТ Р 53367-2009, Таблица А.1 (одинаково для всех 10 компонентов)
            if (c < 5m || c > 50m)
                return false;
            uncertaintyPercent = c <= 20m ? 10m : 7m;
        }
        else if (method == "34723")
        {
            // ГОСТ 34723-2021, Таблица Б.1 (общий диапазон от 1,0 до 50 мг/м³ включительно)
            if (c < 1.0m || c > 50m)
                return false;
            uncertaintyPercent = componentIndex switch
            {
                // 0: Сероводород (H2S)
                0 => c <= 1.4m ? 5m : c <= 14m ? 4m : 2.5m,
                // 1: Метантиол (CH3SH)
                1 => c <= 2.0m ? 10m : c <= 20m ? 4m : 2.5m,
                // 2: Этантиол (C2H5SH)
                2 => c <= 1.3m ? 10m : c <= 2.6m ? 5m : c <= 26m ? 4m : 2.5m,
                // 3, 4: 1-Пропантиол, 2-Пропантиол
                3 or 4 => c <= 1.6m ? 10m : c <= 3.2m ? 5m : c <= 32m ? 4m : 2.5m,
                // 5, 6, 7, 8: Бутантиолы (н-, втор-, трет-, изо-)
                5 or 6 or 7 or 8 => c <= 1.9m ? 10m : c <= 3.8m ? 5m : c <= 38m ? 4m : 2.5m,
                // 9: Карбонилсульфид (COS)
                9 => c <= 1.25m ? 10m : c <= 2.5m ? 5m : c <= 25m ? 4m : 2.5m,
                _ => 10m
            };
        }
        else
        {
            return false;
        }
        decimal delta = c * (uncertaintyPercent / 100m);
        minimum = c - delta;
        maximum = c + delta;
        return true;
    }

    private static bool TryParseDecimal(string text, out decimal value)
    {
        string normalized = text.Replace(',', '.');
        return decimal.TryParse(
        normalized,
        NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
        CultureInfo.InvariantCulture,
        out value) && value >= 0m;
    }

    private static string FormatValue(decimal value)
    {
        return value.ToString("0.#####", CultureInfo.CurrentCulture);
    }

    private void SulfurPage_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.V)
        {
            if (e.OriginalSource is TextBox targetTextBox)
            {
                int index = Array.IndexOf(_analysisInputs, targetTextBox);
                if (index != -1)
                {
                    e.Handled = true;
                    InsertExcelData(_analysisInputs, index);
                    return;
                }
                index = Array.IndexOf(_sampleInputs, targetTextBox);
                if (index != -1)
                {
                    e.Handled = true;
                    InsertExcelData(_sampleInputs, index);
                }
            }
        }
    }

    private static void InsertExcelData(TextBox?[] targetInputs, int startIndex)
    {
        try
        {
            if (!Clipboard.ContainsText(TextDataFormat.UnicodeText))
                return;
            string rawText = Clipboard.GetText(TextDataFormat.UnicodeText);
            if (string.IsNullOrWhiteSpace(rawText))
                return;
            string[] lines = rawText.Split(["\r\n", "\r", "\n"], StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length && (startIndex + i) < targetInputs.Length; i++)
            {
                string[] cells = lines[i].Split('\t');
                if (cells.Length > 0 && targetInputs[startIndex + i] != null)
                {
                    targetInputs[startIndex + i]!.Text = CleanExcelValue(cells[0]);
                }
            }
        }

        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось вставить данные из Excel: {ex.Message}", "Ошибка импорта", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string CleanExcelValue(string rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return string.Empty;
        int plusMinusIndex = rawValue.IndexOf('±');
        if (plusMinusIndex != -1)
            rawValue = rawValue[..plusMinusIndex];
        Match match = Regex.Match(rawValue, @"[0-9]+([.,][0-9]+)?");
        return match.Success ? match.Value.Trim() : string.Empty;
    }

    private void ShowWarning(string message)
    {
        WarningMessage.Text = message;
        FadeInNotification(WarningNotification);
        SystemSounds.Exclamation.Play();
        _warningTimer.Stop();
        _warningTimer.Start();
    }

    private void HideWarning()
    {
        _warningTimer.Stop();
        if (WarningNotification.Visibility != Visibility.Visible)
            return;
        FadeOutNotification(WarningNotification);
    }

    private static void FadeInNotification(Border notification)
    {
        notification.BeginAnimation(UIElement.OpacityProperty, null);
        notification.Opacity = 0;
        notification.Visibility = Visibility.Visible;
        var animation = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(250),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        animation.Completed += (_, _) =>
        {
            notification.BeginAnimation(UIElement.OpacityProperty, null);
            notification.Opacity = 1;
        };
        notification.BeginAnimation(UIElement.OpacityProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private static void FadeOutNotification(Border notification)
    {
        notification.BeginAnimation(UIElement.OpacityProperty, null);
        notification.SetCurrentValue(UIElement.OpacityProperty, notification.Opacity);
        var animation = new DoubleAnimation
        {
            To = 0,
            Duration = TimeSpan.FromMilliseconds(500),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            FillBehavior = FillBehavior.HoldEnd
        };
        animation.Completed += (_, _) =>
        {
            notification.BeginAnimation(UIElement.OpacityProperty, null);
            notification.Visibility = Visibility.Collapsed;
            notification.Opacity = 1;
        };
        notification.BeginAnimation(UIElement.OpacityProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void CellsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var scrollViewer = (ScrollViewer)sender;
        scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - e.Delta);
        e.Handled = true;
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
        if (sender is not Button button) return;
        if (button.Template.FindName("PressFill", button) is not Border pressFill) return;
        Point mousePosition = e.GetPosition(button);
        pressFill.Margin = new Thickness(
        mousePosition.X - pressFill.Width / 2,
        mousePosition.Y - pressFill.Height / 2,
        0,
        0);
    }

}