using System.Globalization;
using System.Text.Json;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Admin;

/// <summary>Log kaydındaki bir alanın Türkçe gösterimi (eski değer yalnızca veri değişikliklerinde dolu olur).</summary>
public sealed record AuditChangeDto(string Field, string Label, string? OldValue, string? NewValue);

/// <summary>
/// Log kayıtlarının Türkçe gösterimi: işlem, tablo ve alan adları; değerler (durumlar, tarihler, evet/hayır, kayıt adları).
/// Log ekranı ve Excel dosyası aynı metni kullanır. Yeni bir tablo veya alan loglanmaya başlarsa buraya da eklenir.
/// </summary>
public static class AuditLabels
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static readonly IReadOnlyDictionary<AuditCategory, string> Categories = new Dictionary<AuditCategory, string>
    {
        [AuditCategory.DataChange] = "Veri değişikliği",
        [AuditCategory.Security] = "Güvenlik",
        [AuditCategory.DataAccess] = "Kişisel veri erişimi",
    };

    public static readonly IReadOnlyDictionary<string, string> Actions = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [AuditActions.Created] = "Oluşturuldu",
        [AuditActions.Updated] = "Güncellendi",
        [AuditActions.Deleted] = "Silindi",
        [AuditActions.MovedToTrash] = "Çöp kutusuna taşındı",
        [AuditActions.RestoredFromTrash] = "Çöp kutusundan geri alındı",
        [AuditActions.LoginSucceeded] = "Giriş yapıldı",
        [AuditActions.LoginFailed] = "Başarısız giriş",
        [AuditActions.LockedOut] = "Hesap kilitlendi",
        [AuditActions.Logout] = "Çıkış yapıldı",
        [AuditActions.PasswordChanged] = "Şifre değiştirildi",
        [AuditActions.PasswordChangeFailed] = "Şifre değiştirme başarısız",
        [AuditActions.PasswordResetRequested] = "Şifre sıfırlama istendi",
        [AuditActions.PasswordReset] = "Şifre sıfırlandı",
        [AuditActions.EmailConfirmed] = "E-posta doğrulandı",
        [AuditActions.InvitationAccepted] = "Davet kabul edildi",
        [AuditActions.SessionTheftSuspected] = "Oturum çalınma şüphesi",
        [AuditActions.UnconfirmedRegistrationDeleted] = "Doğrulanmamış kayıt silindi",
        [AuditActions.StudentViewed] = "Öğrenci bilgisi görüntülendi",
        [AuditActions.NotesViewed] = "Notlar görüntülendi",
        [AuditActions.StudentsExported] = "Öğrenci listesi dışa aktarıldı",
        [AuditActions.RegistryRecordViewed] = "Okul kaydı sorgulandı",
        [AuditActions.TrashViewed] = "Çöp kutusu görüntülendi",
        [AuditActions.AuditLogsExported] = "Log kayıtları dışa aktarıldı",
    };

    public static readonly IReadOnlyDictionary<string, string> Tables = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Auth"] = "Oturum",
        ["Users"] = "Kullanıcılar",
        ["UserRoles"] = "Kullanıcı rolleri",
        ["Students"] = "Öğrenciler",
        ["StudentGuardians"] = "Veliler",
        ["Advisors"] = "Danışmanlar",
        ["AdvisorAssignments"] = "Danışman atamaları",
        ["AdvisorNotes"] = "Danışman notları",
        ["Faculties"] = "Fakülteler",
        ["Departments"] = "Bölümler",
        ["StudentImports"] = "Okul aktarımları",
        ["StudentImportRows"] = "Aktarım satırları",
        ["AuditLogs"] = "Log kayıtları",
    };

    private static readonly Dictionary<string, string> Fields = new(StringComparer.Ordinal)
    {
        ["Id"] = "Kayıt kimliği",

        // Öğrenci
        ["UserId"] = "Kullanıcı hesabı",
        ["Email"] = "E-posta",
        ["FirstName"] = "Ad",
        ["LastName"] = "Soyad",
        ["NationalId"] = "TC kimlik no",
        ["BirthDate"] = "Doğum tarihi",
        ["BirthPlace"] = "Doğum yeri",
        ["Gender"] = "Cinsiyet",
        ["Nationality"] = "Uyruk",
        ["Phone"] = "Telefon",
        ["City"] = "İl",
        ["District"] = "İlçe",
        ["AddressLine"] = "Adres",
        ["PostalCode"] = "Posta kodu",
        ["StudentNumber"] = "Öğrenci no",
        ["DepartmentId"] = "Bölüm",
        ["ClassYear"] = "Sınıf",
        ["EnrollmentDate"] = "Kayıt tarihi",
        ["AcademicStatus"] = "Akademik durum",
        ["RegistrationStatus"] = "Kayıt durumu",
        ["SubmittedAt"] = "Onaya gönderilme zamanı",
        ["ReviewedAt"] = "İnceleme zamanı",
        ["ReviewedByUserId"] = "İnceleyen",
        ["RejectionReason"] = "Ret gerekçesi",
        ["KvkkConsentVersion"] = "KVKK metni sürümü",
        ["KvkkConsentedAt"] = "KVKK onay zamanı",
        ["LastSyncedFromRegistryAt"] = "Okul sisteminden son güncelleme",
        ["DeletedAt"] = "Silinme zamanı",
        ["DeletedByUserId"] = "Silen",
        ["DeletionReason"] = "Silme gerekçesi",

        // Veli
        ["StudentId"] = "Öğrenci",
        ["DisplayOrder"] = "Sıra",
        ["Relationship"] = "Yakınlık",
        ["FullName"] = "Ad soyad",
        ["IsEmergencyContact"] = "Acil durumda aranacak kişi",

        // Danışman
        ["Title"] = "Unvan",
        ["OfficePhone"] = "Ofis telefonu",
        ["OfficeLocation"] = "Ofis yeri",
        ["OfficeHours"] = "Görüşme saatleri",

        // Atama ve not
        ["AdvisorId"] = "Danışman",
        ["AssignedByUserId"] = "Atayan",
        ["StartedAt"] = "Başlangıç",
        ["EndedAt"] = "Bitiş",
        ["Reason"] = "Gerekçe",
        ["AuthorAdvisorId"] = "Yazan danışman",
        ["Type"] = "Tür",
        ["MeetingDate"] = "Görüşme tarihi",
        ["Subject"] = "Konu",
        ["Content"] = "İçerik",
        ["IsDeleted"] = "Silindi",

        // Fakülte / bölüm
        ["Name"] = "Ad",
        ["Code"] = "Kod",
        ["FacultyId"] = "Fakülte",
        ["IsActive"] = "Aktif",

        // Okul aktarımı
        ["Source"] = "Kaynak",
        ["Status"] = "Durum",
        ["RequestedByUserId"] = "İsteyen",
        ["RequestedAt"] = "İstenme zamanı",
        ["ReadyAt"] = "Önizleme hazır olma zamanı",
        ["ExpiresAt"] = "Geçerlilik sonu",
        ["CommitRequestedByUserId"] = "Onaylayan",
        ["CommitRequestedAt"] = "Onay zamanı",
        ["CompletedAt"] = "Tamamlanma zamanı",
        ["FailureReason"] = "Hata nedeni",
        ["TotalRows"] = "Toplam satır",

        // Kullanıcı hesabı
        ["PasswordHash"] = "Şifre",
        ["MustChangePassword"] = "İlk girişte şifre değiştirmeli",
        ["EmailConfirmed"] = "E-posta doğrulandı",
        ["Role"] = "Rol",
        ["RoleId"] = "Rol kimliği",

        // Olay ayrıntıları
        ["email"] = "Denenen e-posta",
        ["reason"] = "Neden",
        ["until"] = "Kilit bitişi",
        ["sent"] = "E-posta gönderildi",
        ["nationalIdShown"] = "TC tam gösterildi",
        ["count"] = "Kayıt sayısı",
        ["found"] = "Okul kaydı bulundu",
        ["format"] = "Dosya biçimi",
        ["rowCount"] = "Satır sayısı",
        ["filters"] = "Filtreler",
        ["userId"] = "Silinen hesap",
        ["retentionDays"] = "Saklama süresi (gün)",
    };

    /// <summary>Değeri bir kaydın kimliği olan alanlar: kimlik yerine kaydın adı gösterilir.</summary>
    internal static readonly IReadOnlySet<string> ReferenceFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "UserId", "StudentId", "DepartmentId", "FacultyId", "AdvisorId", "AuthorAdvisorId",
        "ReviewedByUserId", "DeletedByUserId", "AssignedByUserId", "RequestedByUserId", "CommitRequestedByUserId",
    };

    private static readonly Dictionary<string, string> Values = new(StringComparer.Ordinal)
    {
        // Güvenlik olaylarındaki nedenler
        ["reason:unknown_email"] = "Kayıtlı olmayan e-posta",
        ["reason:wrong_password"] = "Yanlış şifre",
        ["reason:locked_out"] = "Hesap kilitli",
        ["reason:inactive_account"] = "Hesap pasif",
        ["reason:email_not_confirmed"] = "E-posta doğrulanmamış",
        ["reason:wrong_current_password"] = "Mevcut şifre yanlış",

        ["Gender:Female"] = "Kadın",
        ["Gender:Male"] = "Erkek",
        ["Relationship:Mother"] = "Anne",
        ["Relationship:Father"] = "Baba",
        ["Relationship:LegalGuardian"] = "Vasi",
        ["Relationship:Sibling"] = "Kardeş",
        ["Relationship:Spouse"] = "Eş",
        ["Relationship:Relative"] = "Akraba",
        ["Relationship:Other"] = "Diğer",
        ["Status:Pending"] = "Önizleme hazırlanıyor",
        ["Status:Ready"] = "Önizleme hazır",
        ["Status:Committing"] = "Uygulanıyor",
        ["Status:Completed"] = "Tamamlandı",
        ["Status:Failed"] = "Başarısız",
        ["Status:Cancelled"] = "İptal edildi",
        ["Status:Expired"] = "Süresi doldu",
        ["Role:Admin"] = "Admin",
        ["Role:SchoolOfficial"] = "Okul Yetkilisi",
        ["Role:Advisor"] = "Danışman",
        ["Role:Student"] = "Öğrenci",
        ["format:Xlsx"] = "Excel",
        ["format:Pdf"] = "PDF",
    };

    public static string Category(AuditCategory category) => Categories.GetValueOrDefault(category, category.ToString());

    public static string Action(string action) => Actions.GetValueOrDefault(action, action);

    public static string Table(string table) => Tables.GetValueOrDefault(table, table);

    public static string Field(string field) => Fields.GetValueOrDefault(field, field);

    /// <summary>Eski ve yeni değerleri alan alan Türkçe gösterime çevirir.</summary>
    /// <param name="findName">Kimlik alanları için kaydın adını bulur (bulunamazsa kimlik gösterilir).</param>
    internal static IReadOnlyList<AuditChangeDto> Describe(
        IReadOnlyDictionary<string, JsonElement> oldValues,
        IReadOnlyDictionary<string, JsonElement> newValues,
        Func<string, Guid, string?> findName)
    {
        var fields = oldValues.Keys.Concat(newValues.Keys).Distinct(StringComparer.Ordinal);
        return
        [
            .. fields.Select(field => new AuditChangeDto(
                field,
                Field(field),
                oldValues.TryGetValue(field, out var before) ? FormatValue(field, before, findName) : null,
                newValues.TryGetValue(field, out var after) ? FormatValue(field, after, findName) : null)),
        ];
    }

    internal static string? FormatValue(string field, JsonElement value, Func<string, Guid, string?> findName)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Null or JsonValueKind.Undefined:
                return null;
            case JsonValueKind.True:
                return "Evet";
            case JsonValueKind.False:
                return "Hayır";
            case JsonValueKind.Array:
                return string.Join(", ", value.EnumerateArray().Select(item => FormatValue(field, item, findName)).OfType<string>());
            case JsonValueKind.Number when field == "ClassYear" && value.TryGetInt32(out var classYear):
                return classYear == 0 ? "Hazırlık" : $"{classYear}. sınıf";
            case JsonValueKind.String:
                return FormatText(field, value.GetString()!, findName);
            default:
                return value.GetRawText();
        }
    }

    private static string FormatText(string field, string text, Func<string, Guid, string?> findName)
    {
        if (Values.TryGetValue($"{field}:{text}", out var label))
        {
            return label;
        }

        switch (field)
        {
            case "AcademicStatus" when Enum.TryParse<AcademicStatus>(text, out var status):
                return status.ToDisplayName();
            case "RegistrationStatus" when Enum.TryParse<RegistrationStatus>(text, out var registration):
                return registration.ToDisplayName();
            case "Title" when Enum.TryParse<AcademicTitle>(text, out var title):
                return title.ToDisplayName();
            case "Type" when Enum.TryParse<NoteType>(text, out var noteType):
                return noteType.ToDisplayName();
        }

        if ((ReferenceFields.Contains(field) || field == "userId") && Guid.TryParse(text, out var id))
        {
            return findName(field, id) ?? text;
        }

        // Tarih-saat: Türkiye saatiyle; yalnızca tarih: gün.ay.yıl
        if (text.Length >= 19 && text[10] == 'T'
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var moment))
        {
            return TurkeyTime.ToLocal(moment).ToString("dd.MM.yyyy HH:mm", Turkish);
        }

        if (text.Length == 10 && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date.ToString("dd.MM.yyyy", Turkish);
        }

        return text;
    }
}
