using ClosedXML.Excel;
using GateChecker.Infrastructure;
using Microsoft.Win32;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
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

namespace GateChecker.Pages;

public partial class SavePage : Page
{
    private readonly DispatcherTimer _notificationTimer = new()
    {
        Interval = TimeSpan.FromSeconds(3.5)
    };

    public SavePage()
    {
        InitializeComponent();

        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;

        _notificationTimer.Tick += (_, _) => HideNotifications();
    }


    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        bool isEnglish = LanguageManager.CurrentLanguage == "English";

        // Проверяем, был ли выполнен расчет
        var rows = CalculationState.Components;
        if (rows.Count == 0 || !rows.Any(r => r.HasValue))
        {
            string warnText = TryFindResource("Save_NoCalculation") as string
                ?? (isEnglish
                    ? "Perform a calculation before saving the report"
                    : "Сначала выполните расчёт перед сохранением");

            ShowNotification(WarningNotification, WarningMessage, warnText, isWarning: true);
            return;
        }

        bool isPdf = PdfRadioButton.IsChecked == true;
        string defaultFileName = $"GateChecker_Report_{DateTime.Now:yyyy-MM-dd_HH-mm}";

        var dialog = new SaveFileDialog
        {
            FileName = defaultFileName,
            DefaultExt = isPdf ? ".pdf" : ".xlsx",
            Filter = isPdf
                ? "PDF Document (*.pdf)|*.pdf"
                : "Excel Workbook (*.xlsx)|*.xlsx"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            if (isPdf)
            {
                ExportToPdf(dialog.FileName, rows, isEnglish);
            }
            else
            {
                ExportToExcel(dialog.FileName, rows, isEnglish);
            }

            string successText = TryFindResource("Save_Success") as string
                ?? (isEnglish ? "File saved successfully" : "Файл успешно сохранён");

            ShowNotification(SuccessNotification, SuccessMessage, successText, isWarning: false);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                isEnglish ? $"Error saving file: {ex.Message}" : $"Ошибка при сохранении файла: {ex.Message}",
                "GateChecker",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private static void ExportToExcel(string filePath, IReadOnlyList<ComponentConcentration> rows, bool isEnglish)
    {
        string unit = CalculationState.IsSulfurActive
            ? (isEnglish ? "mg/m³" : "мг/м³")
            : (isEnglish ? "mol.%" : "мол.%");

        string[] headers = GetLocalizedHeaders(isEnglish, unit);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("GateChecker");

        // Заголовок отчета
        ws.Cell(1, 1).Value = $"GateChecker — {CalculationState.ActiveMethod}";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 13;

        ws.Cell(2, 1).Value = (isEnglish
            ? "Date: "
            : "Дата: ") + DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.Gray;

        // Шапка таблицы (строка 4)
        int headerRow = 4;
        for (int col = 0; col < headers.Length; col++)
        {
            var cell = ws.Cell(headerRow, col + 1);
            cell.Value = headers[col];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EFEFEF");
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        // Строки данных
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            int excelRow = headerRow + 1 + i;

            ws.Cell(excelRow, 1).Value = r.Name;
            ws.Cell(excelRow, 2).Value = r.Formula;
            ws.Cell(excelRow, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            if (r.HasValue)
            {
                ws.Cell(excelRow, 3).Value = (double)r.Value;
                ws.Cell(excelRow, 4).Value = r.Minimum.HasValue ? (double)r.Minimum.Value : "";
                ws.Cell(excelRow, 5).Value = r.Maximum.HasValue ? (double)r.Maximum.Value : "";
            }

            if (r.SampleValue.HasValue)
            {
                ws.Cell(excelRow, 6).Value = (double)r.SampleValue.Value;
            }

            if (r.IsValid.HasValue)
            {
                var validCell = ws.Cell(excelRow, 7);
                validCell.Value = GetValidityText(r.IsValid.Value, isEnglish);
                validCell.Style.Font.Bold = true;
                validCell.Style.Font.FontColor = r.IsValid.Value
                    ? XLColor.FromHtml("#1B7A43")
                    : XLColor.FromHtml("#C62828");
            }

            // ЗАМЕНИ ЭТОТ ЦИКЛ:
            for (int col = 1; col <= 7; col++)
            {
                ws.Cell(excelRow, col).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

                if (col >= 2)
                {
                    ws.Cell(excelRow, col).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                }
            }
        }


        ws.Columns(1, 7).AdjustToContents();
        for (int col = 1; col <= 7; col++)
        {
            ws.Column(col).Width += 4;
        }

        workbook.SaveAs(filePath);
    }

    private static void ExportToPdf(string filePath, IReadOnlyList<ComponentConcentration> rows, bool isEnglish)
    {
        string unit = CalculationState.IsSulfurActive ? (isEnglish ? "mg/m³" : "мг/м³") : "%";
        string[] headers = GetLocalizedHeaders(isEnglish, unit);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(25);
                page.DefaultTextStyle(x => x.FontFamily("Segoe UI").FontSize(10));

                page.Header().PaddingBottom(10).Row(row =>
                {
                    row.RelativeItem().Text($"GateChecker — {CalculationState.ActiveMethod}")
                        .FontSize(14).Bold();

                    row.ConstantItem(150).AlignRight()
                        .Text(DateTime.Now.ToString("dd.MM.yyyy HH:mm"))
                        .FontColor("#666666");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2.2f); // Компонент
                        columns.RelativeColumn(1.1f); // Формула
                        columns.RelativeColumn(1.5f); // Паспорт анализа
                        columns.RelativeColumn(1.3f); // Минимум
                        columns.RelativeColumn(1.3f); // Максимум
                        columns.RelativeColumn(1.5f); // Паспорт образца
                        columns.RelativeColumn(1.3f); // Валидность
                    });

                    // Шапка
                    table.Header(header =>
                    {
                        foreach (var h in headers)
                        {
                            header.Cell()
                                .Border(0.5f).BorderColor("#BDBDBD")
                                .Background("#F2F2F2")
                                .Padding(6)
                                .AlignCenter()
                                .Text(h).Bold().FontSize(9);
                        }
                    });

                    // Строки
                    foreach (var r in rows)
                    {
                        AddPdfCell(table, r.Name, alignCenter: false);
                        AddPdfCell(table, r.Formula, alignCenter: true);
                        AddPdfCell(table, r.HasValue ? FormatNum(r.Value) : "", alignCenter: true);
                        AddPdfCell(table, r.Minimum.HasValue ? FormatNum(r.Minimum.Value) : "", alignCenter: true);
                        AddPdfCell(table, r.Maximum.HasValue ? FormatNum(r.Maximum.Value) : "", alignCenter: true);
                        AddPdfCell(table, r.SampleValue.HasValue ? FormatNum(r.SampleValue.Value) : "", alignCenter: true);

                        if (r.IsValid.HasValue)
                        {
                            string statusText = GetValidityText(r.IsValid.Value, isEnglish);
                            string statusColor = r.IsValid.Value ? "#1B7A43" : "#C62828";

                            table.Cell()
                                .Border(0.5f).BorderColor("#BDBDBD")
                                .Padding(5)
                                .AlignCenter()
                                .Text(statusText).Bold().FontColor(statusColor);
                        }
                        else
                        {
                            AddPdfCell(table, "", alignCenter: true);
                        }
                    }
                });
            });

        }).GeneratePdf(filePath);
    }

    private static void AddPdfCell(TableDescriptor table, string text, bool alignCenter)
    {
        var cell = table.Cell()
            .Border(0.5f).BorderColor("#BDBDBD")
            .Padding(5);

        if (alignCenter)
            cell.AlignCenter().Text(text);
        else

            cell.AlignLeft().Text(text);
    }

    private static string[] GetLocalizedHeaders(bool isEnglish, string unit)
    {
        return isEnglish
        ? [
        "Component",
"Formula",
$"Analysis passport ({unit})",
"Minimum",
"Maximum",
$"Sample passport ({unit})",
"Validity"
        ]
        : [
        "Компонент",
        "Формула",
        $"Паспорт анализа ({unit})",
        "Минимум",
        "Максимум",
        $"Паспорт образца ({unit})",
        "Валидность"
        ];
    }

    private static string GetValidityText(bool isValid, bool isEnglish)
    {
        if (isEnglish)
            return isValid ? "Valid" : "Invalid";
        return isValid ? "Валидный" : "Не валидный";
    }

    private static string FormatNum(decimal val)
    {
        return val.ToString("0.#####", CultureInfo.CurrentCulture);
    }

    private void ShowNotification(Border targetBorder, TextBlock targetText, string message, bool isWarning)
    {
        HideNotifications();
        targetText.Text = message;
        targetBorder.BeginAnimation(OpacityProperty, null);
        targetBorder.Opacity = 0;
        targetBorder.Visibility = Visibility.Visible;
        var fadeIn = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(250),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        fadeIn.Completed += (_, _) =>
        {
            targetBorder.BeginAnimation(OpacityProperty, null);
            targetBorder.Opacity = 1;
        };
        targetBorder.BeginAnimation(OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);
        if (isWarning)
            SystemSounds.Exclamation.Play();
        else
            SystemSounds.Asterisk.Play();
        _notificationTimer.Stop();
        _notificationTimer.Start();
    }

    private void HideNotifications()
    {
        _notificationTimer.Stop();
        HideSingleBorder(WarningNotification);
        HideSingleBorder(SuccessNotification);
    }

    private static void HideSingleBorder(Border border)
    {
        if (border.Visibility != Visibility.Visible)
            return;
        border.BeginAnimation(OpacityProperty, null);
        border.Visibility = Visibility.Collapsed;
        border.Opacity = 1;
    }

    private void ApproveButton_MouseMove(object sender, MouseEventArgs e)
    {
        if (sender is Button btn)
        {
            if (btn.Template.FindName("RevealBrush", btn) is RadialGradientBrush brush)
            {
                Point pos = e.GetPosition(btn);
                brush.Center = pos;
                brush.GradientOrigin = pos;
            }

            if (btn.Template.FindName("ButtonClip", btn) is RectangleGeometry clip)
            {
                clip.Rect = new Rect(0, 0, btn.ActualWidth, btn.ActualHeight);
            }
        }
    }

    private void ApproveButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Button btn && btn.Template.FindName("PressFill", btn) is Border pressFill)
        {
            Point pos = e.GetPosition(btn);
            double halfSize = pressFill.Width / 2.0;
            Canvas.SetLeft(pressFill, pos.X - halfSize);
            Canvas.SetTop(pressFill, pos.Y - halfSize);
        }
    }

}