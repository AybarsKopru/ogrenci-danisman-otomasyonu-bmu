using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Students;

namespace StudentAdvisory.Application.Exports;

public enum ExportFormat
{
    Xlsx,
    Pdf,
}

/// <summary>Öğrenci listesini dışa aktarma: listeyle aynı filtreler + dosya biçimi.</summary>
public sealed record StudentExportQuery : StudentFilter
{
    public ExportFormat Format { get; init; } = ExportFormat.Xlsx;
}

public sealed class StudentExportQueryValidator : AbstractValidator<StudentExportQuery>
{
    public StudentExportQueryValidator()
    {
        Include(new StudentFilterValidator());
        RuleFor(x => x.Format).IsInEnum().WithName("Dosya biçimi");
    }
}

public sealed class ExportOptions
{
    public const string SectionName = "Export";

    /// <summary>Tek seferde dışa aktarılabilecek en fazla satır (sunucuyu korumak için). Fazlası için filtre kullanılmalı.</summary>
    public int MaxRows { get; set; } = 5000;

    /// <summary>Tek seferde dışa aktarılabilecek en fazla log kaydı.</summary>
    public int MaxAuditLogRows { get; set; } = 20000;
}

/// <summary>Dışa aktarılan satır. KVKK: TC kimlik no ve veli bilgileri dışa aktarılmaz.</summary>
public sealed record StudentExportRow(
    string StudentNumber,
    string FirstName,
    string LastName,
    string Faculty,
    string Department,
    int ClassYear,
    string AcademicStatus,
    string RegistrationStatus,
    string? Phone,
    string Email,
    string? Advisor);

public sealed record StudentExportDocument(
    string Title,
    string GeneratedBy,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<string> FilterSummary,
    IReadOnlyList<StudentExportRow> Rows);

public sealed record ExportFile(string FileName, string ContentType, byte[] Content);

/// <summary>Excel ve PDF dosyalarını üretir (Infrastructure: ClosedXML, QuestPDF).</summary>
public interface IStudentExportRenderer
{
    byte[] RenderExcel(StudentExportDocument document);

    byte[] RenderPdf(StudentExportDocument document);
}

public static class ExportErrors
{
    public static Error TooManyRows(int count, int max) => Error.Validation(
        "export.too_many_rows",
        $"Seçilen filtrelerle {count} öğrenci bulundu; tek seferde en fazla {max} öğrenci dışa aktarılabilir. Lütfen fakülte, bölüm veya sınıf filtresi kullanın.");
}
