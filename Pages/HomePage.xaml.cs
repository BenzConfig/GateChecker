using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GateChecker.Infrastructure;

// Пространства имен встроенного Windows OCR
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace GateChecker.Pages
{
    public partial class HomePage : System.Windows.Controls.Page
    {
        private TextBox[] _sampleInputs;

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

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            ProcessClipboardImport();
        }

        private void ProcessClipboardImport()
        {
            try
            {
                if (!Clipboard.ContainsText(TextDataFormat.Text))
                {
                    MessageBox.Show("Буфер обмена не содержит текстовых данных.", "Импорт", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string rawText = Clipboard.GetText(TextDataFormat.Text);

                if (string.IsNullOrWhiteSpace(rawText))
                    return;

                string[] lines = rawText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

                List<string[]> parsedGridData = new List<string[]>();

                foreach (string line in lines)
                {
                    string[] cells = line.Split('\t');
                    parsedGridData.Add(cells);
                }

                HandleImportedData(parsedGridData);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при доступе к буферу обмена: {ex.Message}", "Ошибка импорта", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void HandleImportedData(List<string[]> tableData)
        {
            if (tableData == null || tableData.Count == 0) return; FillPassportData(tableData);
        }

        private const int ComponentCount = 14;

        private static readonly string[] ComponentNames = {
            "Этан", "Пропан", "н-Бутан", "изо-Бутан", "н-Пентан", "изо-Пентан", "нео-Пентан", "Гексан", "Азот", "Диоксид углерода", "Метан", "Кислород", "Водород", "Гелий"
        };

        private static readonly string[] ComponentFormulas = {
            "C₂H₆", "C₃H₈", "C₄H₁₀", "C₄H₁₀", "C₅H₁₂", "C₅H₁₂", "C₅H₁₂", "C₆+", "N₂", "CO₂", "CH₄", "O₂", "H", "He"
        };

        private const decimal SumMinimum = 99.99m;

        private const decimal SumMaximum = 100.01m;

        private readonly TextBox?[] _analysisInputs = new TextBox?[ComponentCount];

        private readonly TextBlock?[] _minimumValues = new TextBlock?[ComponentCount];

        private readonly TextBlock?[] _maximumValues = new TextBlock?[ComponentCount];

        private readonly Border?[] _minimumCells = new Border?[ComponentCount];

        private readonly Border?[] _maximumCells = new Border?[ComponentCount];

        private readonly Border?[] _validityCells = new Border?[ComponentCount];

        private readonly TextBlock?[] _validityTexts = new TextBlock?[ComponentCount];

        private readonly decimal?[] _calculatedMin = new decimal?[ComponentCount];

        private readonly decimal?[] _calculatedMax = new decimal?[ComponentCount];

        private readonly DispatcherTimer?[] _sampleValidationTimers = new DispatcherTimer?[ComponentCount];

        private readonly Brush?[] _originalInputBrushes = new Brush?[ComponentCount];

        private readonly Brush?[] _originalMinimumBrushes = new Brush?[ComponentCount];

        private readonly Brush?[] _originalMaximumBrushes = new Brush?[ComponentCount];

        private readonly Brush?[] _originalMinimumBackgrounds = new Brush?[ComponentCount];

        private readonly Brush?[] _originalMaximumBackgrounds = new Brush?[ComponentCount];

        private readonly DispatcherTimer _warningTimer = new DispatcherTimer{Interval = TimeSpan.FromSeconds(4)};

        private readonly DispatcherTimer _gostWarningTimer = new DispatcherTimer{Interval = TimeSpan.FromSeconds(6)};

        public HomePage(string selectedMethod = "2020")
        {
            InitializeComponent();

            _analysisInputs = new TextBox[]
            {
                PassportInput1,  PassportInput2,  PassportInput3,  PassportInput4,
                PassportInput5,  PassportInput6,  PassportInput7,  PassportInput8,
                PassportInput9,  PassportInput10, PassportInput11, PassportInput12,
                PassportInput13, PassportInput14
            };

            _sampleInputs = new TextBox[]
            {
                SampleInput1,  SampleInput2,  SampleInput3,  SampleInput4,
                SampleInput5,  SampleInput6,  SampleInput7,  SampleInput8,
                SampleInput9,  SampleInput10, SampleInput11, SampleInput12,
                SampleInput13, SampleInput14
            };

            UpdateSelectedMethod(selectedMethod);
            InitializeCalculationCells();

            _warningTimer.Tick += WarningTimer_Tick;
            _gostWarningTimer.Tick += GostWarningTimer_Tick;
        }

        private void InsertExcelData(TextBox?[] targetInputs, int startIndex)
        {
            try
            {
                if (!Clipboard.ContainsText(TextDataFormat.UnicodeText)) return;

                string rawText = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (string.IsNullOrWhiteSpace(rawText)) return;

                string[] lines = rawText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

                for (int i = 0; i < lines.Length && (startIndex + i) < targetInputs.Length; i++)
                {
                    TextBox? targetBox = targetInputs[startIndex + i];
                    if (targetBox == null) continue;

                    string[] cells = lines[i].Split('\t');
                    if (cells.Length > 0)
                    {
                        string cleanValue = CleanExcelValue(cells[0]);
                        targetBox.Text = cleanValue;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось вставить данные из Excel: {ex.Message}", "Ошибка импорта", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string CleanExcelValue(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue)) return string.Empty;

            int plusMinusIndex = rawValue.IndexOf('±');
            if (plusMinusIndex != -1)
            {
                rawValue = rawValue.Substring(0, plusMinusIndex);
            }

            Match match = Regex.Match(rawValue, @"[0-9]+([.,][0-9]+)?");

            if (match.Success)
            {
                return match.Value.Trim();
            }

            return string.Empty;
        }

        public void FillPassportData(List<string[]> tableData)
        {
            if (tableData == null || tableData.Count == 0) return;

            TextBox[] inputs = new TextBox[]
            {
                PassportInput1,  PassportInput2,  PassportInput3,  PassportInput4,
                PassportInput5,  PassportInput6,  PassportInput7,  PassportInput8,
                PassportInput9,  PassportInput10, PassportInput11, PassportInput12,
                PassportInput13, PassportInput14
            };

            for (int i = 0; i < tableData.Count && i < inputs.Length; i++)
            {
                if (tableData[i] != null && tableData[i].Length > 0)
                {
                    inputs[i].Text = tableData[i][0];
                }
            }
        }

        public void UpdateSelectedMethod(string method)
        {
            SelectedMethodText.Text = method;
        }

        private void InitializeCalculationCells()
        {
            for (int i = 0; i < ComponentCount; i++)
            {
                int row = i + 1;
                int index = i;

                _analysisInputs[i] = DataTableGrid.Children
                    .OfType<TextBox>()
                    .FirstOrDefault(textBox =>
                        Grid.GetRow(textBox) == row &&
                        Grid.GetColumn(textBox) == 1);

                if (_analysisInputs[i] != null)
                {
                    _originalInputBrushes[i] = _analysisInputs[i]!.Foreground;
                    _analysisInputs[i]!.TextChanged += (_, _) => OnAnalysisInputChanged(index);
                }

                _minimumCells[i] = FindCell(row, 2);
                _maximumCells[i] = FindCell(row, 3);

                if (_minimumCells[i] != null)
                {
                    _originalMinimumBrushes[i] = _minimumCells[i]!.BorderBrush;
                    _originalMinimumBackgrounds[i] = _minimumCells[i]!.Background;
                    _minimumValues[i] = CreateResultTextBlock();
                    _minimumCells[i]!.Child = _minimumValues[i];
                }

                if (_maximumCells[i] != null)
                {
                    _originalMaximumBrushes[i] = _maximumCells[i]!.BorderBrush;
                    _originalMaximumBackgrounds[i] = _maximumCells[i]!.Background;
                    _maximumValues[i] = CreateResultTextBlock();
                    _maximumCells[i]!.Child = _maximumValues[i];
                }

                // КОЛОНКА 5: ВАЛИДНОСТЬ
                _validityCells[i] = FindCell(row, 5);
                if (_validityCells[i] != null)
                {
                    _validityTexts[i] = new TextBlock
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        FontFamily = new FontFamily("Manrope"),
                        FontSize = 14,
                        FontWeight = FontWeights.Medium
                    };
                    _validityCells[i]!.Child = _validityTexts[i];
                }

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

            }
        }

        private void OnSampleInputChanged(int index)
        {
            if (_validityTexts[index] != null)
                _validityTexts[index]!.Text = string.Empty;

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
                .FirstOrDefault(border =>
                    Grid.GetRow(border) == row &&
                    Grid.GetColumn(border) == column &&
                    Grid.GetRowSpan(border) == 1 &&
                    Grid.GetColumnSpan(border) == 1);
        }

        private static TextBlock CreateResultTextBlock()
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

            return ComponentNames[index];
        }

        private void CalculateButton_Click(object sender, RoutedEventArgs e)
        {
            decimal componentSum = 0m;
            var invalidComponents = new List<string>();
            var allRows = new List<ComponentConcentration>();

            // Порядок формул строго соответствует строкам 1..14 в HomePage.xaml
            string[] rowFormulas =
            [
                "CH₄", "C₂H₆", "C₃H₈", "C₄H₁₀", "C₄H₁₀", "C₅H₁₂", "C₅H₁₂",
                "C₅H₁₂", "C₆+", "N₂", "CO₂", "H₂", "He", "O₂"
            ];

            for (int i = 0; i < ComponentCount; i++)
            {
                TextBox? input = _analysisInputs[i];
                if (input == null) continue;

                ResetCellAppearance(i);
                string text = input.Text.Trim();
                string displayName = GetComponentDisplayName(i);

                // Читаем значение паспорта образца (если введено)
                decimal? sampleVal = null;
                string sampleRaw = _sampleInputs[i]?.Text.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(sampleRaw) && TryParseConcentration(sampleRaw, out decimal parsedSample))
                {
                    sampleVal = parsedSample;
                }

                if (string.IsNullOrWhiteSpace(text))
                {
                    ClearResult(i);
                    allRows.Add(new ComponentConcentration(i, displayName, rowFormulas[i], 0m, null, null, sampleVal, null, HasValue: false));
                    continue;
                }

                if (!TryParseConcentration(text, out decimal xi))
                {
                    MarkCellAsError(i); ClearResult(i);
                    invalidComponents.Add(displayName);
                    allRows.Add(new ComponentConcentration(i, displayName, rowFormulas[i], 0m, null, null, sampleVal, null, HasValue: false));
                    continue;
                }

                componentSum += xi;

                if (!TryCalculateRange(
                    xi,
                    SelectedMethodText.Text,
                    out decimal minimum,
                    out decimal maximum))
                {
                    MarkCellAsError(i); ClearResult(i);
                    invalidComponents.Add(displayName);
                    allRows.Add(new ComponentConcentration(i, displayName, rowFormulas[i], xi, null, null, sampleVal, null, HasValue: false));
                    continue;
                }

                _calculatedMin[i] = minimum;
                _calculatedMax[i] = maximum;

                _minimumValues[i]!.Text = FormatConcentration(minimum);
                _maximumValues[i]!.Text = FormatConcentration(maximum);

                ValidateSampleRow(i);

                bool? isValid = sampleVal.HasValue ? (sampleVal.Value >= minimum && sampleVal.Value <= maximum) : null;
                allRows.Add(new ComponentConcentration(i, displayName, rowFormulas[i], xi, minimum, maximum, sampleVal, isValid, HasValue: true));
            }

            if (componentSum < SumMinimum || componentSum > SumMaximum)
            {
                ShowWarning(this.TryFindResource("Sum_Not_100") as string ?? "Сумма компонентов не равна 100%",
                            this.TryFindResource("Sum_Actual") as string ?? "Результат: ", componentSum);
            }
            else
            {
                HideWarning();
            }

            if (invalidComponents.Count > 0)
            {
                string baseMessage = this.TryFindResource("Gost_Error") as string ?? "Значение не соответствует ГОСТ";
                string componentsList = string.Join(Environment.NewLine, invalidComponents);
                ShowGostWarning($"{baseMessage}:{Environment.NewLine}{componentsList}");
            }
            else
            {
                HideGostWarning();
            }

            CalculationState.Update(allRows, isSulfur: false, method: $"ГОСТ 31371.7-{SelectedMethodText.Text}");
        }

        private static bool TryParseConcentration(string text, out decimal value)
        {
            string normalized = text.Replace(',', '.');

            return decimal.TryParse(
                normalized,
                NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint |
                NumberStyles.AllowLeadingWhite |
                NumberStyles.AllowTrailingWhite,
                CultureInfo.InvariantCulture,
                out value);
        }

        private static bool TryCalculateRange(decimal xi, string method, out decimal minimum, out decimal maximum)
        {
            minimum = 0m;
            maximum = 0m;

            if (method == "2020")
            {
                if (xi < 0.0010m)
                {
                    return false;
                }
                else if (xi <= 0.010m)
                {
                    minimum = xi * 0.5m;
                    maximum = xi * 3m;
                }
                else if (xi <= 1m)
                {
                    minimum = xi * 0.5m;
                    maximum = xi * 2m;
                }
                else if (xi <= 15m)
                {
                    minimum = xi * 0.5m;
                    maximum = xi * 1.5m;
                }
                else if (xi <= 40m)
                {
                    return false;
                }
                else if (xi <= 75m)
                {
                    minimum = xi * 0.8m;
                    maximum = xi * 1.2m;
                }
                else if (xi <= 90m)
                {
                    minimum = xi * 0.9m;
                    maximum = xi * 1.1m;
                }
                else
                {
                    minimum = xi * 0.95m;
                    maximum = xi * 1.05m;
                }

                return true;
            }

            if (method == "2008")
            {
                if (xi < 0.001m || xi > 100m)
                {
                    return false;
                }
                else if (xi <= 0.1m)
                {
                    minimum = xi * 0m;
                    maximum = xi * 2m;
                }
                else if (xi <= 1m)
                {
                    minimum = xi * 0.5m;
                    maximum = xi * 1.5m;
                }
                else if (xi <= 10m)
                {
                    minimum = xi * 0.9m;
                    maximum = xi * 1.1m;
                }
                else if (xi <= 50m)
                {
                    minimum = xi * 0.95m;
                    maximum = xi * 1.05m;
                }
                else
                {
                    minimum = xi * 0.97m;
                    maximum = xi * 1.03m;
                }

                return true;
            }

            return false;
        }

        private static string FormatConcentration(decimal value)
        {
            return value.ToString("0.##########", CultureInfo.CurrentCulture);
        }

        private void ClearResult(int index)
        {
            _sampleValidationTimers[index]?.Stop();

            _calculatedMin[index] = null;
            _calculatedMax[index] = null;


            if (_minimumValues[index] != null)
                _minimumValues[index]!.Text = string.Empty;

            if (_maximumValues[index] != null)
                _maximumValues[index]!.Text = string.Empty;

            if (_validityTexts[index] != null)
                _validityTexts[index]!.Text = string.Empty;

        }

        private void OnAnalysisInputChanged(int index)
        {
            ResetCellAppearance(index);
            ClearResult(index);
        }

        private void ValidateSampleRow(int index)
        {
            TextBlock? validityText = _validityTexts[index];
            if (validityText == null)
                return;

            if (_calculatedMin[index] is not decimal min || _calculatedMax[index] is not decimal max)
            {
                validityText.ClearValue(TextBlock.TextProperty);
                validityText.Text = string.Empty;
                CalculationState.UpdateSampleValidation(index, null, null);
                return;
            }

            string sampleRaw = _sampleInputs[index]?.Text.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(sampleRaw))
            {
                validityText.ClearValue(TextBlock.TextProperty);
                validityText.Text = string.Empty;
                CalculationState.UpdateSampleValidation(index, null, null);
                return;
            }

            if (!TryParseConcentration(sampleRaw, out decimal sampleValue))
            {
                validityText.SetResourceReference(TextBlock.ForegroundProperty, "RedBrush");
                validityText.SetResourceReference(TextBlock.TextProperty, "Home_Invalid");
                CalculationState.UpdateSampleValidation(index, null, false);
                return;
            }

            bool isValid = sampleValue >= min && sampleValue <= max;
            validityText.SetResourceReference(TextBlock.ForegroundProperty, isValid ? "GreenBrush" : "RedBrush");
            validityText.SetResourceReference(TextBlock.TextProperty, isValid ? "Home_Valid" : "Home_Invalid");

            CalculationState.UpdateSampleValidation(index, sampleValue, isValid);
        }

        private void ResetCellAppearance(int index)
        {
            if (_analysisInputs[index] != null)
            {
                _analysisInputs[index]!.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            }

            if (_minimumCells[index] != null)
            {
                _minimumCells[index]!.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                _minimumCells[index]!.Background = Brushes.Transparent;
            }

            if (_maximumCells[index] != null)
            {
                _maximumCells[index]!.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                _maximumCells[index]!.Background = Brushes.Transparent;
            }
        }

        private void MarkCellAsError(int index)
        {
            if (_analysisInputs[index] != null)
            {
                _analysisInputs[index]!.SetResourceReference(Control.ForegroundProperty, "RedBrush");
            }
        }

        private void ShowWarning(string message, string sumPrefix, decimal sum)
        {
            WarningMessage.Text = message;

            WarningSumMessage.Text =
                $"{sumPrefix.TrimEnd()} {sum.ToString("0.##########", CultureInfo.CurrentCulture)} %";

            FadeInNotification(WarningNotification);

            SystemSounds.Exclamation.Play();

            _warningTimer.Stop();
            _warningTimer.Start();
        }

        private void ShowGostWarning(string message)
        {
            GostWarningMessage.Text = message;

            FadeInNotification(GostWarningNotification);

            SystemSounds.Hand.Play();

            _gostWarningTimer.Stop();
            _gostWarningTimer.Start();
        }

        private void GostWarningTimer_Tick(object? sender, EventArgs e)
        {
            HideGostWarning();
        }

        private void FadeInNotification(Border notification)
        {
            // Останавливаем предыдущую анимацию
            notification.BeginAnimation(
                UIElement.OpacityProperty,
                null);

            notification.Opacity = 0;
            notification.Visibility = Visibility.Visible;

            var animation = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = new Duration(
                    TimeSpan.FromMilliseconds(250)),
                EasingFunction = new CubicEase
                {
                    EasingMode = EasingMode.EaseOut
                },
                FillBehavior = FillBehavior.Stop
            };

            animation.Completed += (sender, args) =>
            {
                notification.BeginAnimation(
                    UIElement.OpacityProperty,
                    null);

                notification.Opacity = 1;
            };

            notification.BeginAnimation(
                UIElement.OpacityProperty,
                animation,
                HandoffBehavior.SnapshotAndReplace);
        }

        private void FadeOutNotification(Border notification, Action onCompleted)
        {
            notification.BeginAnimation(
                UIElement.OpacityProperty,
                null);

            notification.SetCurrentValue(
                UIElement.OpacityProperty,
                notification.Opacity);

            var animation = new DoubleAnimation
            {
                To = 0,
                Duration = new Duration(
                    TimeSpan.FromMilliseconds(500)),
                EasingFunction = new CubicEase
                {
                    EasingMode = EasingMode.EaseIn
                },

                FillBehavior = FillBehavior.HoldEnd
            };

            animation.Completed += (sender, args) =>
            {
                notification.BeginAnimation(
                    UIElement.OpacityProperty,
                    null);

                notification.Visibility = Visibility.Collapsed;
                notification.Opacity = 1;

                onCompleted();
            };

            notification.BeginAnimation(
                UIElement.OpacityProperty,
                animation,
                HandoffBehavior.SnapshotAndReplace);
        }

        private void HideWarning()
        {
            _warningTimer.Stop();

            if (WarningNotification.Visibility != Visibility.Visible)
                return;

            FadeOutNotification(
                WarningNotification,
                () => { });
        }

        private void HideGostWarning()
        {
            _gostWarningTimer.Stop();

            if (GostWarningNotification.Visibility != Visibility.Visible)
                return;

            FadeOutNotification(
                GostWarningNotification,
                () => { });
        }

        private void WarningTimer_Tick(object? sender, EventArgs e)
        {
            HideWarning();
        }

        private void CellsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var scrollViewer = (ScrollViewer)sender;

            scrollViewer.ScrollToHorizontalOffset(
                scrollViewer.HorizontalOffset - e.Delta);

            e.Handled = true;
        }

        private void ApproveButton_MouseMove(object sender, MouseEventArgs e)
        {
            if (sender is not Button button)
                return;

            if (button.Template.FindName("RevealLayer", button) is not Border revealLayer)
                return;

            if (revealLayer.Background is not RadialGradientBrush brush)
                return;

            // Размораживаем кисть через клонирование при первом наведении на конкретную кнопку
            if (brush.IsFrozen)
            {
                brush = brush.Clone();
                revealLayer.Background = brush;
            }

            Point mousePosition = e.GetPosition(button);

            brush.Center = mousePosition;
            brush.GradientOrigin = mousePosition;
        }

        private void ApproveButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Button button)
                return;

            if (button.Template.FindName(
                "PressFill", button) is not Border pressFill)
                return;

            Point mousePosition = e.GetPosition(button);

            double fillWidth = pressFill.Width;
            double fillHeight = pressFill.Height;

            pressFill.Margin = new Thickness(
                mousePosition.X - fillWidth / 2,
                mousePosition.Y - fillHeight / 2,
                0,
                0);
        }


        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            TextBox[] inputs =
            {
                PassportInput1, PassportInput2, PassportInput3, PassportInput4, PassportInput5,
                PassportInput6, PassportInput7, PassportInput8, PassportInput9, PassportInput10,
                PassportInput11, PassportInput12, PassportInput13, PassportInput14,
                SampleInput1, SampleInput2, SampleInput3, SampleInput4, SampleInput5,
                SampleInput6, SampleInput7, SampleInput8, SampleInput9, SampleInput10,
                SampleInput11, SampleInput12, SampleInput13, SampleInput14
            };

            foreach (var input in inputs)
            {
                // Если на этой странице тоже используется подсветка ошибок, раскомментируй строку ниже:
                // ClearErrorState(input);
                input.Text = string.Empty;
            }
        }


    }

}