namespace StudentAdvisory.Domain.Entities;

public enum Gender
{
    Female,
    Male,
}

/// <summary>Veli / yakın kişinin öğrenciyle yakınlığı.</summary>
public enum GuardianRelationship
{
    Mother,
    Father,
    LegalGuardian,
    Sibling,
    Spouse,
    Relative,
    Other,
}

/// <summary>Öğrencinin okuldaki durumu.</summary>
public enum AcademicStatus
{
    /// <summary>Aktif öğrenci.</summary>
    Active,

    /// <summary>Kayıt dondurdu.</summary>
    Frozen,

    /// <summary>Mezun oldu.</summary>
    Graduated,

    /// <summary>Kaydı silindi / ayrıldı.</summary>
    Withdrawn,
}

/// <summary>Öğrencinin sisteme kendi yaptığı kaydın onay durumu.</summary>
public enum RegistrationStatus
{
    /// <summary>Öğrenci İşleri onayı bekleniyor.</summary>
    PendingApproval,

    /// <summary>Onaylandı: kimlik ve okul bilgileri kilitlendi, danışman atanabilir.</summary>
    Approved,

    /// <summary>Reddedildi: öğrenci bilgilerini düzeltip tekrar gönderebilir.</summary>
    Rejected,
}

/// <summary>Akademik unvanlar (YÖK unvan sıralaması).</summary>
public enum AcademicTitle
{
    Professor,
    AssociateProfessor,
    AssistantProfessor,
    LecturerPhd,
    Lecturer,
    ResearchAssistantPhd,
    ResearchAssistant,
}

public static class StatusDisplayExtensions
{
    public static string ToDisplayName(this AcademicStatus status) => status switch
    {
        AcademicStatus.Active => "Aktif",
        AcademicStatus.Frozen => "Kayıt dondurdu",
        AcademicStatus.Graduated => "Mezun",
        AcademicStatus.Withdrawn => "Ayrıldı",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    public static string ToDisplayName(this RegistrationStatus status) => status switch
    {
        RegistrationStatus.PendingApproval => "Onay bekliyor",
        RegistrationStatus.Approved => "Onaylandı",
        RegistrationStatus.Rejected => "Reddedildi",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}

public static class AcademicTitleExtensions
{
    public static string ToDisplayName(this AcademicTitle title) => title switch
    {
        AcademicTitle.Professor => "Prof. Dr.",
        AcademicTitle.AssociateProfessor => "Doç. Dr.",
        AcademicTitle.AssistantProfessor => "Dr. Öğr. Üyesi",
        AcademicTitle.LecturerPhd => "Öğr. Gör. Dr.",
        AcademicTitle.Lecturer => "Öğr. Gör.",
        AcademicTitle.ResearchAssistantPhd => "Arş. Gör. Dr.",
        AcademicTitle.ResearchAssistant => "Arş. Gör.",
        _ => throw new ArgumentOutOfRangeException(nameof(title), title, null),
    };
}
