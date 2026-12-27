using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GateChecker.Pages
{
    public partial class ConverterPage : Page
    {
        private TextBox[] _molInputs = null!;
        private TextBox[] _ppmInputs = null!;
        private record ComponentRow(TextBox MolInput, TextBox PpmInput, TextBlock Result, decimal B, bool IsMercaptan);
        private readonly List<ComponentRow> _rows;
        private const decimal SulfurCoefficient = 1.333m;
        private static readonly Brush ErrorBackground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2D1414"));
        private static readonly Brush ErrorBorder = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D32F2F"));
        private bool _isUpdating;

        internal static class ConverterState
        {
            public record RowSnapshot(string MolText, string PpmText, string ResultText, bool HasMolError, bool HasPpmError);

            public static RowSnapshot[]? Rows { get; set; }
            public static string MolSum { get; set; } = string.Empty;
            public static string PpmSum { get; set; } = string.Empty;
            public static string SulfurResult { get; set; } = string.Empty;

            public static void Clear()
            {
                Rows = null;
                MolSum = string.Empty;
                PpmSum = string.Empty;
                SulfurResult = string.Empty;
            }
        }

        public ConverterPage()
        {
            InitializeComponent();

            _rows = new List<ComponentRow>
            {
                new(H2SInput,        H2SPpmInput,        H2SResult,        1.42m, false),
                new(CH3SHInput,      CH3SHPpmInput,      CH3SHResult,      2.00m, true),
                new(C2H5SHInput,     C2H5SHPpmInput,     C2H5SHResult,     2.58m, true),
                new(C3H7SHInput,     C3H7SHPpmInput,     C3H7SHResult,     3.17m, true),
                new(IC3H7SHInput,    IC3H7SHPpmInput,    IC3H7SHResult,    3.17m, true),
                new(C4H9SHInput,     C4H9SHPpmInput,     C4H9SHResult,     3.75m, true),
                new(TertC4H9SHInput, TertC4H9SHPpmInput, TertC4H9SHResult, 3.75m, true),
                new(IC4H9SHInput,    IC4H9SHPpmInput,    IC4H9SHResult,    3.75m, true),
                new(SecC4H9SHInput,  SecC4H9SHPpmInput,  SecC4H9SHResult,  3.75m, true),
                new(COSInput,        COSPpmInput,        COSResult,        2.50m, false)
            };

            _molInputs = _rows.Select(r => r.MolInput).ToArray();
            _ppmInputs = _rows.Select(r => r.PpmInput).ToArray();

            foreach (var row in _rows)
            {
                row.MolInput.TextChanged += (_, _) => OnCellEdited(row, isMolEdited: true);
                row.PpmInput.TextChanged += (_, _) => OnCellEdited(row, isMolEdited: false);
            }

            // Восстанавливаем сохранённые значения при возврате на страницу
            RestoreState();
        }

        private void Page_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // 1. Хоткей расчёта на Enter
            if (e.Key == Key.Enter)
            {
                if (Keyboard.FocusedElement == ClearButton)
                    return;

                e.Handled = true;
                CalculateButton_Click(CalculateButton, new RoutedEventArgs());
                return;
            }

            // 2. Навигация стрелками
            if (Keyboard.FocusedElement is not TextBox currentBox)
                return;

            TextBox[] _molInputs =
            {
                H2SInput, CH3SHInput, C2H5SHInput, C3H7SHInput, IC3H7SHInput,
                C4H9SHInput, TertC4H9SHInput, IC4H9SHInput, SecC4H9SHInput, COSInput
            };

            TextBox[] _ppmInputs =
            {
                H2SPpmInput, CH3SHPpmInput, C2H5SHPpmInput, C3H7SHPpmInput, IC3H7SHPpmInput,
                C4H9SHPpmInput, TertC4H9SHPpmInput, IC4H9SHPpmInput, SecC4H9SHPpmInput, COSPpmInput
            };

            int rowIndex = Array.IndexOf(_molInputs, currentBox);
            bool isMolCol = rowIndex != -1;

            if (!isMolCol)
            {
                rowIndex = Array.IndexOf(_ppmInputs, currentBox);
                if (rowIndex == -1) return;
            }

            TextBox? targetBox = null;

            switch (e.Key)
            {
                case Key.Up:
                    if (rowIndex > 0)
                        targetBox = isMolCol ? _molInputs[rowIndex - 1] : _ppmInputs[rowIndex - 1];
                    break;

                case Key.Down:
                    if (rowIndex < _molInputs.Length - 1)
                        targetBox = isMolCol ? _molInputs[rowIndex + 1] : _ppmInputs[rowIndex + 1];
                    break;

                case Key.Right:
                    if (isMolCol && (currentBox.CaretIndex == currentBox.Text.Length || currentBox.SelectionLength == currentBox.Text.Length))
                        targetBox = _ppmInputs[rowIndex];
                    break;

                case Key.Left:
                    if (!isMolCol && (currentBox.CaretIndex == 0 || currentBox.SelectionLength == currentBox.Text.Length))
                        targetBox = _ppmInputs[rowIndex];
                    break;
            }

            if (targetBox != null)
            {
                e.Handled = true;
                targetBox.Focus();
                targetBox.SelectAll();
            }
        }

        private void CalculateButton_Click(object sender, RoutedEventArgs e)
        {
            _isUpdating = true;
            try
            {
                foreach (var row in _rows)
                {
                    string molRaw = row.MolInput.Text.Trim();
                    string ppmRaw = row.PpmInput.Text.Trim();

                    // 1. Оба поля пустые
                    if (string.IsNullOrEmpty(molRaw) && string.IsNullOrEmpty(ppmRaw))
                    {
                        ClearErrorState(row.MolInput);
                        ClearErrorState(row.PpmInput);
                        row.Result.Text = string.Empty;
                        continue;
                    }

                    // 2. Считаем от молярной доли (%)
                    if (!string.IsNullOrEmpty(molRaw))
                    {
                        if (!TryParsePositiveDecimal(molRaw, out decimal mol))
                        {
                            SetErrorState(row.MolInput);
                            ClearErrorState(row.PpmInput);
                            row.PpmInput.Text = string.Empty;
                            row.Result.Text = string.Empty;
                            continue;
                        }

                        ClearErrorState(row.MolInput);
                        ClearErrorState(row.PpmInput);

                        decimal ppm = mol * 10_000m;
                        decimal mgM3 = ppm * row.B;

                        row.PpmInput.Text = ppm.ToString("0.#####", CultureInfo.CurrentCulture);
                        row.Result.Text = mgM3.ToString("0.#####", CultureInfo.CurrentCulture);
                    }

                    // 3. Считаем от ppm
                    else
                    {
                        if (!TryParsePositiveDecimal(ppmRaw, out decimal ppm))
                        {
                            SetErrorState(row.PpmInput);
                            ClearErrorState(row.MolInput);
                            row.MolInput.Text = string.Empty;
                            row.Result.Text = string.Empty;
                            continue;
                        }

                        ClearErrorState(row.MolInput);
                        ClearErrorState(row.PpmInput);

                        decimal mol = ppm / 10_000m;
                        decimal mgM3 = ppm * row.B;

                        row.MolInput.Text = mol.ToString("0.#####", CultureInfo.CurrentCulture);
                        row.Result.Text = mgM3.ToString("0.#####", CultureInfo.CurrentCulture);
                    }
                }

                UpdateMercaptansTotal();
            }

            finally
            {
                _isUpdating = false;
                SaveState();
            }

        }

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            _isUpdating = true;
            try
            {
                foreach (var row in _rows)
                {
                    ClearErrorState(row.MolInput);
                    ClearErrorState(row.PpmInput);

                    row.MolInput.Text = string.Empty;
                    row.PpmInput.Text = string.Empty;
                    row.Result.Text = string.Empty;
                }

                MercaptansMolSum.Text = string.Empty;
                MercaptansPpmSum.Text = string.Empty;
                MercaptansSulfurResult.Text = string.Empty;
            }

            finally
            {
                _isUpdating = false;
                ConverterState.Clear();
            }

        }

        private void SaveState()
        {
            ConverterState.Rows = _rows
                .Select(r => new ConverterState.RowSnapshot(
                    r.MolInput.Text,
                    r.PpmInput.Text,
                    r.Result.Text,
                    HasMolError: Equals(r.MolInput.BorderBrush, ErrorBorder),
                    HasPpmError: Equals(r.PpmInput.BorderBrush, ErrorBorder)))
                .ToArray();

            ConverterState.MolSum = MercaptansMolSum.Text;
            ConverterState.PpmSum = MercaptansPpmSum.Text;
            ConverterState.SulfurResult = MercaptansSulfurResult.Text;
        }

        private void RestoreState()
        {
            if (ConverterState.Rows == null || ConverterState.Rows.Length != _rows.Count)
                return;

            _isUpdating = true;
            try
            {
                for (int i = 0; i < _rows.Count; i++)
                {
                    var snap = ConverterState.Rows[i];
                    var row = _rows[i];

                    row.MolInput.Text = snap.MolText;
                    row.PpmInput.Text = snap.PpmText;
                    row.Result.Text = snap.ResultText;

                    if (snap.HasMolError) SetErrorState(row.MolInput);
                    else ClearErrorState(row.MolInput);

                    if (snap.HasPpmError) SetErrorState(row.PpmInput);
                    else ClearErrorState(row.PpmInput);
                }

                MercaptansMolSum.Text = ConverterState.MolSum;
                MercaptansPpmSum.Text = ConverterState.PpmSum;
                MercaptansSulfurResult.Text = ConverterState.SulfurResult;
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private void OnCellEdited(ComponentRow row, bool isMolEdited)
        {
            if (_isUpdating)
                return;

            _isUpdating = true;

            try
            {
                ClearErrorState(row.MolInput);
                ClearErrorState(row.PpmInput);

                if (isMolEdited)
                    row.PpmInput.Text = string.Empty;
                else
                    row.MolInput.Text = string.Empty;

                row.Result.Text = string.Empty;
            }

            finally
            {
                _isUpdating = false;
                SaveState();
            }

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

        private void InsertExcelData(TextBox[] targetColumn, int startIndex)
        {
            if (!Clipboard.ContainsText())
                return;

            string clipboardText = Clipboard.GetText();
            // Разбиваем строки из Excel по переносу строки
            string[] lines = clipboardText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

            // Если в конце скопированного диапазона Excel добавил пустую строку — отбрасываем её
            int count = lines.Length;
            if (count > 0 && string.IsNullOrEmpty(lines[count - 1]))
                count--;

            for (int i = 0; i < count && (startIndex + i) < targetColumn.Length; i++)
            {
                // Если скопировали сразу 2 столбца (через табуляцию) — берём первый столбец
                string cellValue = lines[i].Split('\t')[0].Trim();
                targetColumn[startIndex + i].Text = cellValue;
            }
        }

        private void CellsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var scrollViewer = (ScrollViewer)sender;

            scrollViewer.ScrollToHorizontalOffset(
                scrollViewer.HorizontalOffset - e.Delta);

            e.Handled = true;
        }

        private void UpdateMercaptansTotal()
        {
            decimal totalMol = 0m;
            decimal totalPpm = 0m;
            bool hasAnyMercaptan = false;

            foreach (var row in _rows)
            {
                if (!row.IsMercaptan)
                    continue;

                if (TryParsePositiveDecimal(row.PpmInput.Text.Trim(), out decimal ppm) && ppm > 0)
                {
                    totalPpm += ppm;
                    totalMol += ppm / 10_000m;
                    hasAnyMercaptan = true;
                }
            }

            if (!hasAnyMercaptan)
            {
                MercaptansMolSum.Text = string.Empty;
                MercaptansPpmSum.Text = string.Empty;
                MercaptansSulfurResult.Text = string.Empty;
                return;
            }

            decimal totalSulfurMgM3 = totalPpm * SulfurCoefficient;

            MercaptansMolSum.Text = totalMol.ToString("0.#####", CultureInfo.CurrentCulture);
            MercaptansPpmSum.Text = totalPpm.ToString("0.#####", CultureInfo.CurrentCulture);
            MercaptansSulfurResult.Text = totalSulfurMgM3.ToString("0.#####", CultureInfo.CurrentCulture);
        }

        private static bool TryParsePositiveDecimal(string raw, out decimal value)
        {
            value = 0m;
            if (string.IsNullOrEmpty(raw))
                return false;

            string normalized = raw.Replace(',', '.');
            return decimal.TryParse(
                normalized,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out value
            ) && value >= 0m;
        }

        private static void SetErrorState(TextBox textBox)
        {
            textBox.Background = ErrorBackground;
            textBox.BorderBrush = ErrorBorder;
            textBox.BorderThickness = new Thickness(1);
        }

        private static void ClearErrorState(TextBox textBox)
        {
            textBox.ClearValue(Control.BackgroundProperty);
            textBox.ClearValue(Control.BorderBrushProperty);
            textBox.ClearValue(Control.BorderThicknessProperty);
        }

    }

}