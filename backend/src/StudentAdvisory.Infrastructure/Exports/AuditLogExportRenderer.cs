using System.Globalization;
using ClosedXML.Excel;
using StudentAdvisory.Application.Admin;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Infrastructure.Exports;

/// <summary>Log kayıtlarını Excel'e yazar (ClosedXML). Alan adları ve değerler ekrandakiyle aynı Türkçe gösterimdedir.</summary>
public sealed class AuditLogExportRenderer : IAuditLogExportRenderer
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] Headers =
        ["Zaman", "Kategori", "İşlem", "Tablo", "Kayıt", "Kullanıcı", "Kullanıcı e-postası", "IP adresi", "Ayrıntılar", "Destek kodu"];

    public byte[] RenderExcel(AuditLogExportDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        using var workbook = new XLWorkbook();
        workbook.Properties.Title = "Log Kayıtları";
        workbook.Properties.Author = document.GeneratedBy;
        workbook.Properties.Comments = StudentExportRenderer.PrivacyNotice;

        var sheet = workbook.Worksheets.Add("Loglar");
        var row = 1;
        sheet.Cell(row, 1).SetValue("Log Kayıtları");
        sheet.Cell(row, 1).Style.Font.SetBold().Font.SetFontSize(14);
        row++;
        sheet.Cell(row++, 1).SetValue($"Oluşturan: {document.GeneratedBy} · {FormatDate(document.GeneratedAt)} · {document.Rows.Count} kayıt");
        if (document.FilterSummary.Count > 0)
        {
            sheet.Cell(row++, 1).SetValue("Filtre: " + string.Join(" · ", document.FilterSummary));
        }

        sheet.Cell(row, 1).SetValue(StudentExportRenderer.PrivacyNotice);
        sheet.Cell(row++, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.DarkRed);
        row++;

        var headerRow = row;
        for (var column = 0; column < Headers.Length; column++)
        {
            sheet.Cell(headerRow, column + 1).SetValue(Headers[column]);
        }

        var header = sheet.Range(headerRow, 1, headerRow, Headers.Length);
        header.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#1D4ED8")).Font.SetFontColor(XLColor.White);

        foreach (var log in document.Rows)
        {
            row++;
            // Tüm hücreler metin olarak yazılır: log'daki bir değer (ör. ad) Excel'de formül olarak çalışamaz
            sheet.Cell(row, 1).SetValue(FormatDate(log.Timestamp));
            sheet.Cell(row, 2).SetValue(AuditLabels.Category(log.Category));
            sheet.Cell(row, 3).SetValue(AuditLabels.Action(log.Action));
            sheet.Cell(row, 4).SetValue(AuditLabels.Table(log.TableName));
            sheet.Cell(row, 5).SetValue(log.RecordLabel ?? log.RecordId);
            sheet.Cell(row, 6).SetValue(log.UserName ?? (log.UserId is null ? "Sistem" : "Silinmiş kullanıcı"));
            sheet.Cell(row, 7).SetValue(log.UserEmail ?? string.Empty);
            sheet.Cell(row, 8).SetValue(log.IpAddress ?? string.Empty);
            sheet.Cell(row, 9).SetValue(string.Join(Environment.NewLine, log.Changes.Select(FormatChange)));
            sheet.Cell(row, 10).SetValue(log.TraceId ?? string.Empty);
        }

        if (document.Rows.Count > 0)
        {
            sheet.Range(headerRow, 1, row, Headers.Length).SetAutoFilter();
        }

        sheet.SheetView.FreezeRows(headerRow);
        sheet.Columns(1, Headers.Length).AdjustToContents(headerRow, row);

        // Çok satırlı ayrıntı sütunu ekranı kaplamasın: sabit genişlik + satır kaydırma
        sheet.Column(9).Width = 80;
        sheet.Column(9).Style.Alignment.SetWrapText();
        sheet.Range(headerRow + 1, 1, Math.Max(row, headerRow + 1), Headers.Length).Style.Alignment.SetVertical(XLAlignmentVerticalValues.Top);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string FormatChange(AuditChangeDto change) => change switch
    {
        { OldValue: null, NewValue: null } => $"{change.Label}: (boş)",
        { OldValue: null } => $"{change.Label}: {change.NewValue}",
        { NewValue: null } => $"{change.Label}: {change.OldValue} → (boş)",
        _ => $"{change.Label}: {change.OldValue} → {change.NewValue}",
    };

    private static string FormatDate(DateTimeOffset value) => TurkeyTime.ToLocal(value).ToString("dd.MM.yyyy HH:mm:ss", Turkish);
}
