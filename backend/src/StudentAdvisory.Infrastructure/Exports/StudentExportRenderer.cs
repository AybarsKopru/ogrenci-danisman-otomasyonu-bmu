using System.Globalization;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Exports;

namespace StudentAdvisory.Infrastructure.Exports;

/// <summary>Öğrenci listesini Excel (ClosedXML) ve PDF (QuestPDF) olarak üretir.</summary>
public sealed class StudentExportRenderer : IStudentExportRenderer
{
    public const string PrivacyNotice =
        "Bu belge kişisel veri içerir. 6698 sayılı KVKK kapsamında korunmalı, yalnızca görev amacıyla kullanılmalı ve yetkisiz kişilerle paylaşılmamalıdır.";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] Headers =
        ["Öğrenci No", "Ad", "Soyad", "Fakülte", "Bölüm", "Sınıf", "Akademik Durum", "Kayıt Durumu", "Telefon", "E-posta", "Danışman"];

    // PDF'te sayfa genişliği için fakülte ve kayıt durumu sütunları gösterilmez
    private static readonly string[] PdfHeaders = ["Öğrenci No", "Ad", "Soyad", "Bölüm", "Sınıf", "Durum", "Telefon", "E-posta", "Danışman"];

    static StudentExportRenderer()
    {
        // QuestPDF Topluluk lisansı: yıllık geliri 1 milyon USD altındaki kurumlar ve kâr amacı gütmeyenler için ücretsiz
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] RenderExcel(StudentExportDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        using var workbook = new XLWorkbook();
        workbook.Properties.Title = document.Title;
        workbook.Properties.Author = document.GeneratedBy;
        workbook.Properties.Comments = PrivacyNotice;

        var sheet = workbook.Worksheets.Add("Öğrenciler");
        var row = 1;
        sheet.Cell(row, 1).SetValue(document.Title);
        sheet.Cell(row, 1).Style.Font.SetBold().Font.SetFontSize(14);
        row++;
        sheet.Cell(row++, 1).SetValue($"Oluşturan: {document.GeneratedBy} · {FormatDate(document.GeneratedAt)} · {document.Rows.Count} öğrenci");
        if (document.FilterSummary.Count > 0)
        {
            sheet.Cell(row++, 1).SetValue("Filtre: " + string.Join(" · ", document.FilterSummary));
        }

        sheet.Cell(row, 1).SetValue(PrivacyNotice);
        sheet.Cell(row++, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.DarkRed);
        row++;

        var headerRow = row;
        for (var column = 0; column < Headers.Length; column++)
        {
            sheet.Cell(headerRow, column + 1).SetValue(Headers[column]);
        }

        var header = sheet.Range(headerRow, 1, headerRow, Headers.Length);
        header.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#1D4ED8")).Font.SetFontColor(XLColor.White);

        foreach (var student in document.Rows)
        {
            row++;
            // Tüm hücreler metin olarak yazılır: Excel bir değeri formül olarak çalıştıramaz (formül enjeksiyonuna karşı)
            sheet.Cell(row, 1).SetValue(student.StudentNumber);
            sheet.Cell(row, 2).SetValue(student.FirstName);
            sheet.Cell(row, 3).SetValue(student.LastName);
            sheet.Cell(row, 4).SetValue(student.Faculty);
            sheet.Cell(row, 5).SetValue(student.Department);
            sheet.Cell(row, 6).SetValue(FormatClassYear(student.ClassYear));
            sheet.Cell(row, 7).SetValue(student.AcademicStatus);
            sheet.Cell(row, 8).SetValue(student.RegistrationStatus);
            sheet.Cell(row, 9).SetValue(student.Phone ?? string.Empty);
            sheet.Cell(row, 10).SetValue(student.Email);
            sheet.Cell(row, 11).SetValue(student.Advisor ?? string.Empty);
        }

        if (document.Rows.Count > 0)
        {
            sheet.Range(headerRow, 1, row, Headers.Length).SetAutoFilter();
        }

        sheet.SheetView.FreezeRows(headerRow);
        sheet.Columns(1, Headers.Length).AdjustToContents(headerRow, row);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public byte[] RenderPdf(StudentExportDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(1.2f, Unit.Centimetre);
            page.DefaultTextStyle(style => style.FontSize(8));

            page.Header().PaddingBottom(8).Column(column =>
            {
                column.Item().Text(document.Title).FontSize(15).Bold();
                column.Item().Text($"Oluşturan: {document.GeneratedBy} · {FormatDate(document.GeneratedAt)} · {document.Rows.Count} öğrenci")
                    .FontColor(Colors.Grey.Darken2);
                if (document.FilterSummary.Count > 0)
                {
                    column.Item().Text("Filtre: " + string.Join(" · ", document.FilterSummary)).FontColor(Colors.Grey.Darken2);
                }
            });

            page.Content().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(55); // Öğrenci no
                    columns.RelativeColumn(1.2f); // Ad
                    columns.RelativeColumn(1.2f); // Soyad
                    columns.RelativeColumn(1.6f); // Bölüm
                    columns.ConstantColumn(38); // Sınıf
                    columns.RelativeColumn(1); // Durum
                    columns.ConstantColumn(80); // Telefon
                    columns.RelativeColumn(2); // E-posta
                    columns.RelativeColumn(1.8f); // Danışman
                });

                table.Header(headerRow =>
                {
                    foreach (var title in PdfHeaders)
                    {
                        headerRow.Cell().Background(Colors.Blue.Darken3).Padding(4).Text(title).FontColor(Colors.White).Bold();
                    }
                });

                var index = 0;
                foreach (var student in document.Rows)
                {
                    var background = index++ % 2 == 0 ? Colors.White : Colors.Grey.Lighten4;
                    foreach (var value in new[]
                    {
                        student.StudentNumber, student.FirstName, student.LastName, student.Department, FormatClassYear(student.ClassYear),
                        student.AcademicStatus, student.Phone ?? "-", student.Email, student.Advisor ?? "-",
                    })
                    {
                        table.Cell().Background(background).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(value);
                    }
                }
            });

            page.Footer().PaddingTop(6).Row(row =>
            {
                row.RelativeItem().Text(PrivacyNotice).FontSize(6.5f).FontColor(Colors.Grey.Darken1);
                row.ConstantItem(70).AlignRight().Text(text =>
                {
                    text.Span("Sayfa ");
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        })).GeneratePdf();
    }

    private static string FormatDate(DateTimeOffset utc) => TurkeyTime.ToLocal(utc).ToString("dd.MM.yyyy HH:mm", Turkish);

    private static string FormatClassYear(int classYear) => classYear == 0 ? "Hazırlık" : classYear.ToString(Turkish);
}
