using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>
/// Danışmanın bir öğrenci hakkındaki notu. Not öğrenciye bağlıdır: öğrenci aktarılınca notları yalnızca
/// yeni (o anki) danışmanı okuyabilir. Notu yalnızca yazan danışman, o öğrencinin danışmanıyken düzenleyebilir.
/// Konu ve içerik veritabanında şifreli saklanır. Notlar silinmez, "silindi" olarak işaretlenir (iz kalır).
/// </summary>
public sealed class AdvisorNote : Entity, IHasTimestamps
{
    public const int SubjectMaxLength = 200;
    public const int ContentMaxLength = 5000;

    private AdvisorNote()
    {
    }

    public AdvisorNote(Guid studentId, Guid authorAdvisorId, NoteType type, DateOnly? meetingDate, string subject, string content)
    {
        StudentId = studentId;
        AuthorAdvisorId = authorAdvisorId;
        Apply(type, meetingDate, subject, content);
    }

    public Guid StudentId { get; private set; }
    public Student? Student { get; private set; }

    /// <summary>Notu yazan danışman (öğrenci aktarılsa da değişmez).</summary>
    public Guid AuthorAdvisorId { get; private set; }
    public Advisor? AuthorAdvisor { get; private set; }

    public NoteType Type { get; private set; }

    /// <summary>Görüşmenin yapıldığı gün (genel notlarda boş olabilir).</summary>
    public DateOnly? MeetingDate { get; private set; }

    public string Subject { get; private set; } = null!;
    public string Content { get; private set; } = null!;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    public void Update(NoteType type, DateOnly? meetingDate, string subject, string content)
    {
        EnsureNotDeleted();
        Apply(type, meetingDate, subject, content);
    }

    public void Delete(DateTimeOffset now)
    {
        EnsureNotDeleted();
        IsDeleted = true;
        DeletedAt = now;
    }

    private void Apply(NoteType type, DateOnly? meetingDate, string subject, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        if (type.IsInteraction() && meetingDate is null)
        {
            throw new DomainRuleException("note.meeting_date_required", "Görüşme notlarında görüşme tarihi zorunludur.");
        }

        Type = type;
        MeetingDate = meetingDate;
        Subject = subject.Trim();
        Content = content.Trim();
    }

    private void EnsureNotDeleted()
    {
        if (IsDeleted)
        {
            throw new DomainRuleException("note.deleted", "Silinmiş not değiştirilemez.");
        }
    }
}
