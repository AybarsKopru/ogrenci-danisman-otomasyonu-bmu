namespace StudentAdvisory.Domain.Entities;

/// <summary>Danışman notunun türü.</summary>
public enum NoteType
{
    /// <summary>Yüz yüze görüşme.</summary>
    Meeting,

    /// <summary>Çevrim içi (görüntülü) görüşme.</summary>
    OnlineMeeting,

    /// <summary>Telefon görüşmesi.</summary>
    PhoneCall,

    /// <summary>E-posta yazışması.</summary>
    Email,

    /// <summary>Görüşmeye bağlı olmayan genel not.</summary>
    General,
}

public static class NoteTypeExtensions
{
    /// <summary>Bir görüşmeyi kaydeden türler (görüşme tarihi zorunlu).</summary>
    public static bool IsInteraction(this NoteType type) => type != NoteType.General;

    public static string ToDisplayName(this NoteType type) => type switch
    {
        NoteType.Meeting => "Yüz yüze görüşme",
        NoteType.OnlineMeeting => "Çevrim içi görüşme",
        NoteType.PhoneCall => "Telefon görüşmesi",
        NoteType.Email => "E-posta",
        NoteType.General => "Genel not",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}
